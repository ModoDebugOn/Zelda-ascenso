using System;
using System.Numerics;
using Ascend.Domain;

namespace Ascend.Application
{
    /// <summary>
    /// The game's Ascend: before rising it checks, in three steps, that it can. Each step that fails
    /// stops there and says why:
    /// 1. Beam of rays going up from the crown: is there a ceiling above the whole capsule?  (if not: NoCeiling)
    /// 2. Ray going down from "max thickness" above the ceiling: where does it end?       (if it doesn't see it: CeilingTooThick)
    /// 3. Ghost capsule, slightly bigger than the character, on that face: does it fit?         (if not: DoesNotFit)
    /// </summary>
    public sealed class PlayableAscend : IAscendMode
    {
        // So as not to start exactly on a surface: rays fail on the exact edge.
        const float Clearance = 0.05f;

        readonly IPhysicsWorld world;

        /// <summary>Can be changed at any time: the next evaluation already uses the new ones.</summary>
        public AscendRules Rules { get; set; }

        public AscendKind Kind => AscendKind.Playable;

        public PlayableAscend(IPhysicsWorld world, AscendRules rules)
        {
            this.world = world ?? throw new ArgumentNullException(nameof(world));
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
        }

        public AscendEvaluation Evaluate(Vector3 feet)
        {
            // 1. The beam: one ray in the center and a ring around it, all from just below the crown
            //    (if they came from the exact crown, with the ceiling touching the head they would start inside it).
            var beam = CastBeam(feet);
            foreach (var ray in beam)
                if (!ray.HitPoint.HasValue)
                    return new AscendEvaluation(FailureReason.NoCeiling, feet, beam);
            Vector3 ceiling = beam[0].HitPoint.Value;

            // 2. The top face: a ray going down from "max thickness" above the ceiling.
            //    If the ceiling is thicker, the ray starts inside the stone and doesn't see it: it hits nothing.
            Vector3 downRayStart = ceiling + Vector3.UnitY * (Rules.MaxThickness + Clearance);
            if (!world.CastRay(downRayStart, -Vector3.UnitY, Rules.MaxThickness + Clearance, out Vector3 surface)
                || surface.Y <= ceiling.Y + Clearance)
                return new AscendEvaluation(FailureReason.CeilingTooThick, feet, beam, ceiling, downRayStart,
                    maxThickness: Rules.MaxThickness);

            // 3. The ghost capsule with its feet on that face: the margin enlarges it sideways and upward.
            float radius = Rules.CapsuleRadius + Rules.CapsuleMargin;
            float height = Rules.CapsuleHeight + Rules.CapsuleMargin;
            var reason = world.IsCapsuleFree(surface + Vector3.UnitY * Clearance, radius, height) ? FailureReason.None : FailureReason.DoesNotFit;
            return new AscendEvaluation(reason, feet, beam, ceiling, downRayStart, surface, Rules.MaxThickness, radius, height);
        }

        /// <summary>The central ray first and then the ring, spread in a circle just inside the capsule's edge.</summary>
        AscendEvaluation.BeamRay[] CastBeam(Vector3 feet)
        {
            var beam = new AscendEvaluation.BeamRay[Rules.BeamRays + 1];
            Vector3 crown = feet + Vector3.UnitY * (Rules.CapsuleHeight - Clearance);
            float distance = Rules.CeilingReach + Clearance;
            float ringRadius = Rules.CapsuleRadius - Clearance;

            for (int i = 0; i < beam.Length; i++)
            {
                Vector3 origin = crown;
                if (i > 0)
                {
                    double angle = 2.0 * Math.PI * (i - 1) / Rules.BeamRays;
                    origin += new Vector3((float)Math.Cos(angle), 0f, (float)Math.Sin(angle)) * ringRadius;
                }
                bool hits = world.CastRay(origin, Vector3.UnitY, distance, out Vector3 hitPoint);
                beam[i] = new AscendEvaluation.BeamRay(origin, hits ? hitPoint : (Vector3?)null, distance);
            }
            return beam;
        }
    }
}
