using System;
using System.Numerics;
using Ascend.Domain;

namespace Ascend.Application
{
    /// <summary>
    /// The developers' tool the Ascend was born from: it can always rise, and it rises
    /// a fixed distance straight up, through whatever is there. It checks nothing, so it doesn't
    /// need to ask the world anything. It is the video's "before": it can leave you inside the rock.
    /// </summary>
    public sealed class DebugNoclip : IAscendMode
    {
        /// <summary>Meters it rises each time. Can be changed at any time.</summary>
        public float Distance { get; set; }

        public AscendKind Kind => AscendKind.Noclip;

        public DebugNoclip(float distance)
        {
            if (distance <= 0f) throw new ArgumentOutOfRangeException(nameof(distance));
            Distance = distance;
        }

        /// <summary>Always valid: the destination is "that many meters higher", no matter what's there.</summary>
        public AscendEvaluation Evaluate(Vector3 feet) =>
            new AscendEvaluation(FailureReason.None, feet, surface: feet + Vector3.UnitY * Distance);
    }
}
