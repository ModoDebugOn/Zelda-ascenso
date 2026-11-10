using System.Collections.Generic;
using System.Numerics;
using Ascend.Domain;

namespace Ascend.Application
{
    /// <summary>
    /// Everything an Ascend check found out, step by step. What wasn't computed
    /// (because an earlier step failed) stays null: that way the gizmos draw exactly how far
    /// the check got, without repeating any calculation on their own.
    /// </summary>
    public sealed class AscendEvaluation
    {
        /// <summary>A ray of the rising beam: where it comes from and where it hits (null if it found no ceiling).</summary>
        public readonly struct BeamRay
        {
            public Vector3 Origin { get; }
            public Vector3? HitPoint { get; }

            /// <summary>Where it ends: at the hit point or, if it hit nothing, at the end of its reach.</summary>
            public Vector3 End { get; }

            /// <param name="reach">Meters it travels upward if it hits nothing.</param>
            public BeamRay(Vector3 origin, Vector3? hitPoint, float reach)
            {
                Origin = origin;
                HitPoint = hitPoint;
                End = hitPoint ?? origin + Vector3.UnitY * reach;
            }
        }

        public FailureReason Reason { get; }
        public bool IsValid => Reason == FailureReason.None;

        /// <summary>The character's feet when the check was made.</summary>
        public Vector3 Feet { get; }

        /// <summary>Step 1: the beam of rays going up (central one first). Empty if it was never cast.</summary>
        public IReadOnlyList<BeamRay> Beam { get; }

        /// <summary>Step 1: where the central ray hits (the bottom face of the ceiling).</summary>
        public Vector3? Ceiling { get; }

        /// <summary>Step 2: where the ray that goes down looking for the top face starts.</summary>
        public Vector3? DownRayStart { get; }

        /// <summary>Step 2: the thickest ceiling that can be crossed (how far it looks for the top face).</summary>
        public float? MaxThickness { get; }

        /// <summary>Step 2: the top face of the ceiling, where the feet would rest.</summary>
        public Vector3? Surface { get; }

        /// <summary>Step 3: radius of the ghost capsule that checks whether it fits (the character's plus the margin).</summary>
        public float? GhostRadius { get; }

        /// <summary>Step 3: height of the ghost capsule, with its feet on the <see cref="Surface"/>.</summary>
        public float? GhostHeight { get; }

        /// <summary>Ceiling thickness, from <see cref="Ceiling"/> to <see cref="Surface"/>; null if the top face wasn't found.</summary>
        public float? Thickness => Ceiling.HasValue && Surface.HasValue ? Surface.Value.Y - Ceiling.Value.Y : (float?)null;

        /// <summary>Where the feet end up if it can rise; null if not.</summary>
        public Vector3? Destination => IsValid ? Surface : null;

        public AscendEvaluation(FailureReason reason, Vector3 feet, IReadOnlyList<BeamRay> beam = null,
            Vector3? ceiling = null, Vector3? downRayStart = null, Vector3? surface = null,
            float? maxThickness = null, float? ghostRadius = null, float? ghostHeight = null)
        {
            Reason = reason;
            Feet = feet;
            Beam = beam ?? new BeamRay[0];
            Ceiling = ceiling;
            DownRayStart = downRayStart;
            Surface = surface;
            MaxThickness = maxThickness;
            GhostRadius = ghostRadius;
            GhostHeight = ghostHeight;
        }
    }
}
