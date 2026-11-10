using System;
using System.Numerics;
using Ascend.Application;
using Ascend.Domain;
using NUnit.Framework;

namespace Ascend.Tests
{
    /// <summary>
    /// The ascent phase by phase. Parameters: 2 m/s, 0.4 s of preparation, 0.3 s of exit, 0.5 m hop.
    /// A 5 m Ascend takes 0.4 + 5 / 2 + 0.3 = 3.2 s.
    /// </summary>
    public sealed class AscentTests
    {
        const float Error = 0.001f;
        static readonly AscentParameters Parameters = new AscentParameters(2f, 0.4f, 0.3f, 0.5f);

        static AscendEvaluation UpToFive() =>
            new AscendEvaluation(FailureReason.None, Vector3.Zero, surface: new Vector3(0f, 5f, 0f));

        static Ascent NewAscent() => new Ascent(UpToFive(), Parameters);

        [Test]
        public void Ascent_waits_still_while_preparing()
        {
            var ascent = NewAscent();
            ascent.Advance(0.3f);

            Assert.AreEqual(AscentPhase.Preparing, ascent.Phase);
            Assert.AreEqual(0f, ascent.Feet.Y, Error);
        }

        [Test]
        public void Ascent_ends_at_destination_on_time()
        {
            var ascent = NewAscent();

            ascent.Advance(3.19f);
            Assert.IsFalse(ascent.Finished, "At 3.19 s it is still exiting.");

            ascent.Advance(0.02f);
            Assert.IsTrue(ascent.Finished);
            Assert.AreEqual(5f, ascent.Feet.Y, Error);
        }

        [Test]
        public void Exit_hop_passes_above_destination()
        {
            var ascent = NewAscent();
            ascent.Advance(0.4f + 2.5f + 0.15f);   // right in the middle of the exit

            Assert.AreEqual(AscentPhase.Exiting, ascent.Phase);
            Assert.AreEqual(5.5f, ascent.Feet.Y, Error);
        }

        [Test]
        public void Big_and_small_steps_give_the_same_result()
        {
            var big = NewAscent();
            var small = NewAscent();

            big.Advance(1.5f);
            for (int i = 0; i < 150; i++) small.Advance(0.01f);

            Assert.AreEqual(big.Phase, small.Phase);
            Assert.AreEqual(big.Feet.Y, small.Feet.Y, Error);
        }

        [Test]
        public void Noclip_rises_its_distance_without_preparation_or_hop()
        {
            // As the demo sets it up: the noclip with preparation and exit at 0.
            var evaluation = new DebugNoclip(distance: 5f).Evaluate(Vector3.Zero);
            var ascent = new Ascent(evaluation, new AscentParameters(2f, 0f, 0f, 0f));

            ascent.Advance(0f);
            Assert.AreEqual(AscentPhase.Rising, ascent.Phase, "No preparation: it starts rising right away.");

            ascent.Advance(2.5f);
            Assert.IsTrue(ascent.Finished, "5 m at 2 m/s, no hop.");
            Assert.AreEqual(5f, ascent.Feet.Y, Error);
        }

        [Test]
        public void Cannot_begin_an_invalid_ascent()
        {
            var doesNotFit = new AscendEvaluation(FailureReason.DoesNotFit, Vector3.Zero);

            Assert.Throws<ArgumentException>(() => new Ascent(doesNotFit, Parameters));
            Assert.Throws<ArgumentException>(() => new Ascent(UpToFive(), default), "Parameters not set.");
        }
    }
}
