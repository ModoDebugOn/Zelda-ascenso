using System;
using System.Numerics;
using Ascend.Domain;

namespace Ascend.Application
{
    /// <summary>
    /// An ascent in progress, phase by phase: Preparing → Rising (fixed speed) → Exiting (hop) → Finished.
    /// It knows nothing about the clock: whoever uses it passes in the time with <see cref="Advance"/>, so in a test
    /// it can be done entirely in an instant. It only moves vertically: the destination is right above the feet.
    /// With preparation and exit at 0 (as in the noclip), it just rises.
    /// </summary>
    public sealed class Ascent
    {
        readonly Vector3 destination;
        readonly AscentParameters parameters;

        public AscentPhase Phase { get; private set; }

        /// <summary>Where the feet are now.</summary>
        public Vector3 Feet { get; private set; }

        /// <summary>Seconds since the current phase started.</summary>
        public float TimeInPhase { get; private set; }

        public bool Finished => Phase == AscentPhase.Finished;

        /// <param name="evaluation">Must be valid (and therefore carry a destination).</param>
        public Ascent(AscendEvaluation evaluation, AscentParameters parameters)
        {
            if (evaluation == null) throw new ArgumentNullException(nameof(evaluation));
            if (!evaluation.IsValid) throw new ArgumentException("Cannot rise: " + evaluation.Reason, nameof(evaluation));
            // An uninitialized struct (default) has speed 0: it would never get there.
            if (parameters.Speed <= 0f) throw new ArgumentException("Ascent speed not set.", nameof(parameters));

            destination = evaluation.Destination.Value;
            this.parameters = parameters;
            Feet = evaluation.Feet;
            Phase = AscentPhase.Preparing;
        }

        /// <summary>
        /// Advances <paramref name="dt"/> seconds. If a phase ends in that time, what's left over is
        /// spent on the next one: the result is the same with big steps as with small steps.
        /// </summary>
        public void Advance(float dt)
        {
            // While phases keep ending, it goes on to the next one (even with 0 s left: phases lasting 0,
            // like the noclip's exit, pass right away). If a phase doesn't end, it has already spent all of dt.
            while (!Finished)
            {
                AscentPhase before = Phase;
                switch (Phase)
                {
                    case AscentPhase.Preparing:
                        dt = Wait(dt, parameters.PrepTime, AscentPhase.Rising);
                        break;
                    case AscentPhase.Rising:
                        dt = Rise(dt);
                        break;
                    case AscentPhase.Exiting:
                        dt = Exit(dt);
                        break;
                }
                if (Phase == before) break;
            }
        }

        /// <summary>Still until the phase's duration is up. Returns the leftover time.</summary>
        float Wait(float dt, float duration, AscentPhase next)
        {
            float remaining = duration - TimeInPhase;
            if (dt < remaining)
            {
                TimeInPhase += dt;
                return 0f;
            }
            SwitchTo(next);
            return dt - remaining;
        }

        /// <summary>At a fixed speed up to the destination's height.</summary>
        float Rise(float dt)
        {
            float toGo = destination.Y - Feet.Y;
            float step = parameters.Speed * dt;
            if (step < toGo)
            {
                Feet += Vector3.UnitY * step;
                TimeInPhase += dt;
                return 0f;
            }
            Feet = destination;
            SwitchTo(AscentPhase.Exiting);
            return dt - toGo / parameters.Speed;
        }

        /// <summary>The hop: a parabola that rises the exit height and returns to the destination.</summary>
        float Exit(float dt)
        {
            float leftover = Wait(dt, parameters.ExitTime, AscentPhase.Finished);
            if (Finished)
            {
                Feet = destination;
                return leftover;
            }
            float s = TimeInPhase / parameters.ExitTime;                            // from 0 to 1
            Feet = destination + Vector3.UnitY * (4f * parameters.ExitHeight * s * (1f - s));   // 0 → height → 0
            return leftover;
        }

        void SwitchTo(AscentPhase phase)
        {
            Phase = phase;
            TimeInPhase = 0f;
        }
    }
}
