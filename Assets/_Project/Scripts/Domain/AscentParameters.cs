using System;

namespace Ascend.Domain
{
    /// <summary>
    /// How it rises, once it's been decided that it can: speed, timings and the final hop.
    /// (Whether it can rise is decided by the <see cref="AscendRules"/>.)
    /// </summary>
    public readonly struct AscentParameters
    {
        /// <summary>m/s crossing the ceiling. Fixed: a thicker ceiling takes longer.</summary>
        public float Speed { get; }

        /// <summary>Seconds still before rising (the arm going up). The noclip doesn't use it.</summary>
        public float PrepTime { get; }

        /// <summary>Seconds the exit hop lasts. The noclip doesn't use it.</summary>
        public float ExitTime { get; }

        /// <summary>Meters the hop rises above the destination.</summary>
        public float ExitHeight { get; }

        public AscentParameters(float speed, float prepTime, float exitTime, float exitHeight)
        {
            if (speed <= 0f) throw new ArgumentOutOfRangeException(nameof(speed));
            if (prepTime < 0f) throw new ArgumentOutOfRangeException(nameof(prepTime));
            if (exitTime < 0f) throw new ArgumentOutOfRangeException(nameof(exitTime));
            if (exitHeight < 0f) throw new ArgumentOutOfRangeException(nameof(exitHeight));

            Speed = speed;
            PrepTime = prepTime;
            ExitTime = exitTime;
            ExitHeight = exitHeight;
        }

        public static AscentParameters Default =>
            new AscentParameters(speed: 3f, prepTime: 0.4f, exitTime: 0.3f, exitHeight: 0.5f);
    }
}
