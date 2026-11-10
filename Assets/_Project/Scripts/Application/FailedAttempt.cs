using System;
using System.Numerics;
using Ascend.Domain;

namespace Ascend.Application
{
    /// <summary>
    /// An Ascend that fails, phase by phase: Preparing → Rising → Holding → Descending → Finished.
    /// It starts just like a good ascent and each failure reason looks different:
    /// - No ceiling: it rises a little in the air, finds nothing and falls.
    /// - Ceiling too thick: it sinks into the ceiling, shakes while stuck and the ceiling ejects it downward.
    /// - Does not fit: it crosses the ceiling until its head peeks out, sees there's no room and goes back the way it came.
    /// It always ends where it started. Like <see cref="Ascent"/>, it knows nothing about the clock: it moves on with <see cref="Advance"/>.
    /// </summary>
    public sealed class FailedAttempt
    {
        // The shake when stuck in the ceiling: meters sideways and turns per second (in radians).
        const float Shake = 0.04f;
        const float ShakeFrequency = 50f;

        readonly Vector3 startAt;
        readonly float riseSpeed;
        readonly float prepTime;
        readonly float summit;              // height of the feet at the top of the attempt
        readonly float holdTime;
        readonly float descentSpeed;   // the speed it starts descending at
        readonly float descentGravity;    // 0 = descends at a fixed speed

        public FailureReason Reason { get; }
        public AttemptPhase Phase { get; private set; }

        /// <summary>Where the feet are now.</summary>
        public Vector3 Feet { get; private set; }

        /// <summary>Seconds since the current phase started.</summary>
        public float TimeInPhase { get; private set; }

        public bool Finished => Phase == AttemptPhase.Finished;

        /// <summary>It has already hit the failure reason: from here on you can see it can't.</summary>
        public bool Rejected => Phase >= AttemptPhase.Holding;

        /// <param name="evaluation">Must not be valid. With a thick ceiling it carries the ceiling; when it doesn't fit, the surface.</param>
        /// <param name="characterHeight">From feet to crown: to know when the head touches the ceiling.</param>
        public FailedAttempt(AscendEvaluation evaluation, float characterHeight, AscentParameters ascent, AttemptParameters attempt)
        {
            if (evaluation == null) throw new ArgumentNullException(nameof(evaluation));
            if (evaluation.IsValid) throw new ArgumentException("It can rise: there is no failed attempt.", nameof(evaluation));
            // Uninitialized structs (default): speed or gravity 0 would never get there.
            if (ascent.Speed <= 0f) throw new ArgumentException("Ascent speed not set.", nameof(ascent));
            if (attempt.Gravity <= 0f) throw new ArgumentException("Attempt parameters not set.", nameof(attempt));

            Reason = evaluation.Reason;
            startAt = evaluation.Feet;
            riseSpeed = ascent.Speed;
            prepTime = ascent.PrepTime;

            switch (Reason)
            {
                case FailureReason.NoCeiling:
                    summit = startAt.Y + attempt.JumpHeight;
                    holdTime = 0f;
                    descentSpeed = 0f;
                    descentGravity = attempt.Gravity;
                    break;
                case FailureReason.CeilingTooThick:
                    if (!evaluation.Ceiling.HasValue) throw new ArgumentException("The ceiling is missing.", nameof(evaluation));
                    // The crown touches the ceiling with the feet "height" below it; and from there, it sinks.
                    summit = evaluation.Ceiling.Value.Y - characterHeight + attempt.Sink;
                    holdTime = attempt.StuckTime;
                    descentSpeed = attempt.EjectSpeed;
                    descentGravity = attempt.Gravity;
                    break;
                case FailureReason.DoesNotFit:
                    if (!evaluation.Surface.HasValue) throw new ArgumentException("The surface is missing.", nameof(evaluation));
                    // With the crown "peek height" above the top face.
                    summit = evaluation.Surface.Value.Y - characterHeight + attempt.PeekHeight;
                    holdTime = attempt.PeekTime;
                    descentSpeed = riseSpeed;
                    descentGravity = 0f;
                    break;
                default:
                    throw new ArgumentException("Unknown failure reason: " + Reason, nameof(evaluation));
            }
            summit = Math.Max(summit, startAt.Y);

            Feet = startAt;
            Phase = AttemptPhase.Preparing;
        }

        /// <summary>
        /// Advances <paramref name="dt"/> seconds. If a phase ends in that time, what's left over is
        /// spent on the next one: the result is the same with big steps as with small steps.
        /// </summary>
        public void Advance(float dt)
        {
            while (!Finished)
            {
                AttemptPhase before = Phase;
                switch (Phase)
                {
                    case AttemptPhase.Preparing:
                        dt = Wait(dt, prepTime, AttemptPhase.Rising);
                        break;
                    case AttemptPhase.Rising:
                        dt = Rise(dt);
                        break;
                    case AttemptPhase.Holding:
                        dt = Hold(dt);
                        break;
                    case AttemptPhase.Descending:
                        dt = Lower(dt);
                        break;
                }
                if (Phase == before) break;
            }
        }

        /// <summary>Still until the phase's duration is up. Returns the leftover time.</summary>
        float Wait(float dt, float duration, AttemptPhase next)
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

        /// <summary>At the speed of a good ascent up to the top of the attempt.</summary>
        float Rise(float dt)
        {
            float toGo = summit - Feet.Y;
            float step = riseSpeed * dt;
            if (step < toGo)
            {
                Feet += Vector3.UnitY * step;
                TimeInPhase += dt;
                return 0f;
            }
            Feet = InColumn(summit);
            SwitchTo(AttemptPhase.Holding);
            return dt - toGo / riseSpeed;
        }

        /// <summary>Still at the top; when stuck in the ceiling, it also shakes sideways.</summary>
        float Hold(float dt)
        {
            float leftover = Wait(dt, holdTime, AttemptPhase.Descending);
            Feet = InColumn(summit);
            if (Phase == AttemptPhase.Holding && Reason == FailureReason.CeilingTooThick)
            {
                float t = TimeInPhase * ShakeFrequency;
                Feet += new Vector3((float)Math.Sin(t), 0f, (float)Math.Cos(t * 0.9)) * Shake;
            }
            return leftover;
        }

        /// <summary>From the top to the ground: falling (with initial speed if the ceiling ejects it) or at a fixed speed.</summary>
        float Lower(float dt)
        {
            float remaining = DescentTime() - TimeInPhase;
            if (dt < remaining)
            {
                TimeInPhase += dt;
                float t = TimeInPhase;
                Feet = InColumn(summit - (descentSpeed * t + 0.5f * descentGravity * t * t));
                return 0f;
            }
            Feet = startAt;
            SwitchTo(AttemptPhase.Finished);
            return dt - remaining;
        }

        /// <summary>
        /// How long it takes to descend the height of the top. With gravity, solving for t in d = v·t + ½·g·t²;
        /// without it, d / v.
        /// </summary>
        float DescentTime()
        {
            float elevation = summit - startAt.Y;
            if (elevation <= 0f) return 0f;
            if (descentGravity <= 0f) return elevation / descentSpeed;
            float v = descentSpeed;
            return (-v + (float)Math.Sqrt(v * v + 2f * descentGravity * elevation)) / descentGravity;
        }

        /// <summary>Right above where it started, at this height.</summary>
        Vector3 InColumn(float elevation) => new Vector3(startAt.X, elevation, startAt.Z);

        void SwitchTo(AttemptPhase phase)
        {
            Phase = phase;
            TimeInPhase = 0f;
        }
    }
}
