using System;
using System.Numerics;
using Ascend.Application;
using Ascend.Domain;
using NUnit.Framework;

namespace Ascend.Tests
{
    /// <summary>
    /// The failed attempt for each reason. A 2 m character with feet on the ground (y = 0); ceiling at 3 m.
    /// Ascent at 2 m/s with 0.4 s of preparation. Attempt: 0.8 m hop, sinks 0.35 m, peeks 0.6 m, gravity 20.
    /// </summary>
    public sealed class FailedAttemptTests
    {
        const float Error = 0.001f;
        const float Height = 2f;
        static readonly AscentParameters Ascent = new AscentParameters(2f, 0.4f, 0.3f, 0.5f);
        static readonly AttemptParameters Attempt = new AttemptParameters(0.8f, 0.35f, 0.5f, 4f, 0.6f, 0.6f, 20f);

        static readonly Vector3 Feet = new Vector3(1f, 0f, 2f);
        static readonly Vector3 Ceiling = new Vector3(1f, 3f, 2f);
        static readonly Vector3 Surface = new Vector3(1f, 3.5f, 2f);

        static FailedAttempt NoCeiling() =>
            new FailedAttempt(new AscendEvaluation(FailureReason.NoCeiling, Feet), Height, Ascent, Attempt);

        static FailedAttempt ThickCeiling() =>
            new FailedAttempt(new AscendEvaluation(FailureReason.CeilingTooThick, Feet, ceiling: Ceiling), Height, Ascent, Attempt);

        static FailedAttempt DoesNotFit() =>
            new FailedAttempt(new AscendEvaluation(FailureReason.DoesNotFit, Feet, ceiling: Ceiling, surface: Surface), Height, Ascent, Attempt);

        /// <summary>Advances in 10 ms steps until finished; returns the highest height of the feet.</summary>
        static float MaxHeight(FailedAttempt attempt)
        {
            float highest = attempt.Feet.Y;
            for (int i = 0; i < 1000 && !attempt.Finished; i++)
            {
                attempt.Advance(0.01f);
                highest = Math.Max(highest, attempt.Feet.Y);
            }
            return highest;
        }

        [TestCase(FailureReason.NoCeiling)]
        [TestCase(FailureReason.CeilingTooThick)]
        [TestCase(FailureReason.DoesNotFit)]
        public void Always_ends_where_it_started(FailureReason reason)
        {
            var attempt = reason == FailureReason.NoCeiling ? NoCeiling() : reason == FailureReason.DoesNotFit ? DoesNotFit() : ThickCeiling();
            MaxHeight(attempt);

            Assert.IsTrue(attempt.Finished);
            Assert.AreEqual(Feet.X, attempt.Feet.X, Error);
            Assert.AreEqual(Feet.Y, attempt.Feet.Y, Error);
            Assert.AreEqual(Feet.Z, attempt.Feet.Z, Error);
        }

        [Test]
        public void Prepares_still_like_a_good_ascent()
        {
            var attempt = ThickCeiling();
            attempt.Advance(0.3f);

            Assert.AreEqual(AttemptPhase.Preparing, attempt.Phase);
            Assert.IsFalse(attempt.Rejected, "It is not yet known that it will fail.");
            Assert.AreEqual(0f, attempt.Feet.Y, Error);
        }

        [Test]
        public void No_ceiling_hops_in_the_air_and_falls()
        {
            var attempt = NoCeiling();
            attempt.Advance(0.4f + 0.8f / 2f);   // preparation + rising 0.8 m: at the top

            Assert.AreEqual(0.8f, attempt.Feet.Y, Error);
            Assert.AreEqual(0.8f, MaxHeight(attempt), Error, "It rises no further: it falls right away.");
        }

        [Test]
        public void Thick_ceiling_sinks_only_a_little_and_shakes()
        {
            var attempt = ThickCeiling();
            attempt.Advance(0.4f + 1.35f / 2f + 0.2f);   // preparation + rising 1.35 m + a while stuck

            Assert.AreEqual(AttemptPhase.Holding, attempt.Phase);
            Assert.IsTrue(attempt.Rejected);
            Assert.AreEqual(1.35f, attempt.Feet.Y, Error, "Crown at 3.35: sunk 0.35 m into the ceiling.");
            Assert.AreNotEqual(Feet.X, attempt.Feet.X, "Stuck, it shakes sideways.");
        }

        [Test]
        public void Thick_ceiling_ejects_faster_than_free_fall()
        {
            var attempt = ThickCeiling();
            attempt.Advance(0.4f + 1.35f / 2f + 0.5f + 0.1f);   // 0.1 s after the jam ends

            // Falling alone, in 0.1 s it would drop ½·20·0.1² = 0.1 m; ejected at 4 m/s, 0.4 + 0.1 = 0.5 m.
            Assert.AreEqual(AttemptPhase.Descending, attempt.Phase);
            Assert.AreEqual(1.35f - 0.5f, attempt.Feet.Y, Error);
        }

        [Test]
        public void Not_fitting_peeks_its_head_and_descends_as_it_rose()
        {
            var attempt = DoesNotFit();

            Assert.AreEqual(2.1f, MaxHeight(attempt), Error, "Crown at 4.1: peeks 0.6 m above the top face (3.5).");
        }

        [Test]
        public void Big_and_small_steps_give_the_same_result()
        {
            var big = ThickCeiling();
            var small = ThickCeiling();

            big.Advance(1.8f);
            for (int i = 0; i < 180; i++) small.Advance(0.01f);

            Assert.AreEqual(big.Phase, small.Phase);
            Assert.AreEqual(big.Feet.Y, small.Feet.Y, Error);
        }

        [Test]
        public void No_failed_attempt_if_it_can_rise_or_data_is_missing()
        {
            var valid = new AscendEvaluation(FailureReason.None, Feet, surface: Surface);
            var thickWithoutCeiling = new AscendEvaluation(FailureReason.CeilingTooThick, Feet);

            Assert.Throws<ArgumentException>(() => new FailedAttempt(valid, Height, Ascent, Attempt));
            Assert.Throws<ArgumentException>(() => new FailedAttempt(thickWithoutCeiling, Height, Ascent, Attempt));
            Assert.Throws<ArgumentException>(() =>
                new FailedAttempt(new AscendEvaluation(FailureReason.NoCeiling, Feet), Height, Ascent, default), "Parameters not set.");
        }
    }
}
