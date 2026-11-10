using System;

namespace Ascend.Domain
{
    /// <summary>
    /// What an Ascend that fails looks like, depending on the failure reason. The rising speed and the preparation
    /// are those of a normal ascent (<see cref="AscentParameters"/>): until it hits, it looks like it will work.
    /// </summary>
    public readonly struct AttemptParameters
    {
        /// <summary>No ceiling: meters it rises in the air before falling.</summary>
        public float JumpHeight { get; }

        /// <summary>Ceiling too thick: meters the head sinks into the ceiling before getting stuck.</summary>
        public float Sink { get; }

        /// <summary>Ceiling too thick: seconds stuck, shaking.</summary>
        public float StuckTime { get; }

        /// <summary>Ceiling too thick: downward m/s with which the ceiling ejects it.</summary>
        public float EjectSpeed { get; }

        /// <summary>Does not fit: meters the head peeks above the top face.</summary>
        public float PeekHeight { get; }

        /// <summary>Does not fit: seconds with the head peeking before coming back down.</summary>
        public float PeekTime { get; }

        /// <summary>m/s² of the fall (no ceiling and thick ceiling). When it doesn't fit it descends at the rising speed.</summary>
        public float Gravity { get; }

        public AttemptParameters(float jumpHeight, float sink, float stuckTime, float ejectSpeed,
            float peekHeight, float peekTime, float gravity)
        {
            if (jumpHeight < 0f) throw new ArgumentOutOfRangeException(nameof(jumpHeight));
            if (sink < 0f) throw new ArgumentOutOfRangeException(nameof(sink));
            if (stuckTime < 0f) throw new ArgumentOutOfRangeException(nameof(stuckTime));
            if (ejectSpeed < 0f) throw new ArgumentOutOfRangeException(nameof(ejectSpeed));
            if (peekHeight < 0f) throw new ArgumentOutOfRangeException(nameof(peekHeight));
            if (peekTime < 0f) throw new ArgumentOutOfRangeException(nameof(peekTime));
            if (gravity <= 0f) throw new ArgumentOutOfRangeException(nameof(gravity));

            JumpHeight = jumpHeight;
            Sink = sink;
            StuckTime = stuckTime;
            EjectSpeed = ejectSpeed;
            PeekHeight = peekHeight;
            PeekTime = peekTime;
            Gravity = gravity;
        }

        public static AttemptParameters Default =>
            new AttemptParameters(jumpHeight: 0.8f, sink: 0.35f, stuckTime: 0.5f, ejectSpeed: 4f,
                peekHeight: 0.6f, peekTime: 0.6f, gravity: 20f);
    }
}
