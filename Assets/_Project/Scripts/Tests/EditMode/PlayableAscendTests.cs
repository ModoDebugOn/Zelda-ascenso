using System.Linq;
using System.Numerics;
using Ascend.Application;
using Ascend.Domain;
using NUnit.Framework;

namespace Ascend.Tests
{
    /// <summary>
    /// The dungeon's cases, with hand-made boxes. Link has his feet at the origin and the default rules:
    /// 2 x 1 capsule, ceiling less than 6 m from the crown, max thickness 2 m, 5 cm margin.
    /// </summary>
    public sealed class PlayableAscendTests
    {
        const float Error = 0.001f;

        static AscendEvaluation Evaluate(BoxWorld world) =>
            new PlayableAscend(world, AscendRules.Default).Evaluate(Vector3.Zero);

        [Test]
        public void No_ceiling_cannot_rise()
        {
            var evaluation = Evaluate(new BoxWorld());

            Assert.AreEqual(FailureReason.NoCeiling, evaluation.Reason);
            Assert.AreEqual(9, evaluation.Beam.Count, "The central ray and the 8 in the ring.");
            Assert.IsTrue(evaluation.Beam.All(r => !r.HitPoint.HasValue));
            Assert.IsNull(evaluation.Destination);
        }

        [Test]
        public void Thin_ceiling_with_room_above_rises_to_its_top_face()
        {
            // As between two dungeon levels: a 0.5 m slab, 4.5 m above the floor.
            var evaluation = Evaluate(new BoxWorld().Slab(4.5f, 5f));

            Assert.AreEqual(FailureReason.None, evaluation.Reason);
            Assert.AreEqual(4.5f, evaluation.Ceiling.Value.Y, Error);
            Assert.AreEqual(5f, evaluation.Destination.Value.Y, Error);
            Assert.AreEqual(0.5f, evaluation.Thickness.Value, Error);
        }

        [Test]
        public void Ceiling_thicker_than_the_maximum_is_not_crossed()
        {
            // Like the rock above the rock room: 5 m.
            var evaluation = Evaluate(new BoxWorld().Slab(4.5f, 9.5f));

            Assert.AreEqual(FailureReason.CeilingTooThick, evaluation.Reason);
            Assert.AreEqual(4.5f, evaluation.Ceiling.Value.Y, Error);
            Assert.IsNotNull(evaluation.DownRayStart, "The down ray was cast (and started inside the stone).");
            Assert.IsNull(evaluation.Surface);
        }

        [Test]
        public void Thin_ceiling_with_a_1_2_m_gap_above_does_not_fit()
        {
            // Like the bedroom under the attic.
            var evaluation = Evaluate(new BoxWorld().Slab(4.5f, 5f).Slab(6.2f, 6.7f));

            Assert.AreEqual(FailureReason.DoesNotFit, evaluation.Reason);
            Assert.AreEqual(5f, evaluation.Surface.Value.Y, Error);
            Assert.IsNull(evaluation.Destination);
        }

        [Test]
        public void If_a_beam_ray_finds_no_ceiling_it_cannot_rise()
        {
            // Under the edge of a slab: the center has a ceiling, the +x side doesn't.
            var world = new BoxWorld().Box(new Vector3(-10f, 4.5f, -10f), new Vector3(0.2f, 5f, 10f));
            var evaluation = Evaluate(world);

            Assert.AreEqual(FailureReason.NoCeiling, evaluation.Reason);
            Assert.IsTrue(evaluation.Beam[0].HitPoint.HasValue, "The central ray does hit.");
            Assert.IsTrue(evaluation.Beam.Any(r => !r.HitPoint.HasValue));
        }

        [Test]
        public void Ceiling_out_of_reach_does_not_count()
        {
            // Crown at 2 m + 6 of reach = 8 m: a slab at 9 m isn't seen.
            var evaluation = Evaluate(new BoxWorld().Slab(9f, 9.5f));

            Assert.AreEqual(FailureReason.NoCeiling, evaluation.Reason);
        }

        [Test]
        public void A_box_on_top_of_the_ceiling_ends_on_top_of_the_box()
        {
            var world = new BoxWorld().Slab(4.5f, 5f)
                .Box(new Vector3(-0.6f, 5f, -0.6f), new Vector3(0.6f, 5.8f, 0.6f));
            var evaluation = Evaluate(world);

            Assert.AreEqual(FailureReason.None, evaluation.Reason);
            Assert.AreEqual(5.8f, evaluation.Destination.Value.Y, Error);
        }

        [Test]
        public void Ghost_capsule_margin_rejects_tight_spots()
        {
            // Above there's a wall 0.52 m from the center: Link (radius 0.5) would fit, the ghost (0.55) wouldn't.
            var world = new BoxWorld().Slab(4.5f, 5f)
                .Box(new Vector3(0.52f, 5f, -10f), new Vector3(1f, 9f, 10f));

            Assert.AreEqual(FailureReason.DoesNotFit, Evaluate(world).Reason);

            var noMargin = new AscendRules(2f, 0.5f, 6f, 2f, capsuleMargin: 0f, beamRays: 8);
            Assert.AreEqual(FailureReason.None, new PlayableAscend(world, noMargin).Evaluate(Vector3.Zero).Reason);
        }

        [Test]
        public void Rays_end_at_the_ceiling_or_at_their_reach()
        {
            // Under the edge of a slab: some rays hit and others don't.
            var world = new BoxWorld().Box(new Vector3(-10f, 4.5f, -10f), new Vector3(0.2f, 5f, 10f));

            foreach (var ray in Evaluate(world).Beam)
            {
                if (ray.HitPoint.HasValue)
                    Assert.AreEqual(ray.HitPoint.Value.Y, ray.End.Y, Error);
                else
                    Assert.AreEqual(6f, ray.End.Y - ray.Origin.Y, 0.1f, "The 6 m reach (plus the clearance).");
            }
        }

        [Test]
        public void Ghost_capsule_is_the_character_plus_the_margin()
        {
            var evaluation = Evaluate(new BoxWorld().Slab(4.5f, 5f));

            Assert.AreEqual(0.55f, evaluation.GhostRadius.Value, Error);
            Assert.AreEqual(2.05f, evaluation.GhostHeight.Value, Error);
            Assert.AreEqual(2f, evaluation.MaxThickness.Value, Error);

            var noCeiling = Evaluate(new BoxWorld());
            Assert.IsNull(noCeiling.GhostRadius, "Without reaching step 3 there is no ghost capsule.");
        }

        [Test]
        public void Noclip_allows_rising_even_through_rock()
        {
            // It doesn't look at the world: it doesn't even receive it. It rises its 5 m and ends inside the rock.
            var evaluation = new DebugNoclip(distance: 5f).Evaluate(Vector3.Zero);

            Assert.IsTrue(evaluation.IsValid);
            Assert.AreEqual(5f, evaluation.Destination.Value.Y, Error);
        }
    }
}
