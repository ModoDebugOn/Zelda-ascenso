using System;

namespace Ascend.Domain
{
    /// <summary>
    /// The numbers that decide when the Ascend can be used. Changing one changes which ceilings can
    /// be crossed: with a max thickness of 6 m, for example, you could leave the mountain.
    /// </summary>
    public sealed class AscendRules
    {
        /// <summary>Height of the character's capsule, from feet to crown.</summary>
        public float CapsuleHeight { get; }

        /// <summary>Radius of the character's capsule. The beam of rays has this same radius.</summary>
        public float CapsuleRadius { get; }

        /// <summary>How many meters above the crown to look for a ceiling.</summary>
        public float CeilingReach { get; }

        /// <summary>The thickest ceiling that can be crossed, in meters.</summary>
        public float MaxThickness { get; }

        /// <summary>
        /// How much bigger than the character the ghost capsule that checks the fit above is
        /// (in meters, per side). A little margin avoids appearing right against a wall.
        /// </summary>
        public float CapsuleMargin { get; }

        /// <summary>Rays in the beam's outer ring (besides the central ray).</summary>
        public int BeamRays { get; }

        public AscendRules(float capsuleHeight, float capsuleRadius, float ceilingReach, float maxThickness,
            float capsuleMargin, int beamRays)
        {
            if (capsuleRadius <= 0f) throw new ArgumentOutOfRangeException(nameof(capsuleRadius));
            if (capsuleHeight < 2f * capsuleRadius) throw new ArgumentOutOfRangeException(nameof(capsuleHeight), "The capsule cannot be shorter than it is wide.");
            if (ceilingReach <= 0f) throw new ArgumentOutOfRangeException(nameof(ceilingReach));
            if (maxThickness <= 0f) throw new ArgumentOutOfRangeException(nameof(maxThickness));
            if (capsuleMargin < 0f) throw new ArgumentOutOfRangeException(nameof(capsuleMargin));
            if (beamRays < 3) throw new ArgumentOutOfRangeException(nameof(beamRays), "With fewer than 3 rays the ring does not surround the capsule.");

            CapsuleHeight = capsuleHeight;
            CapsuleRadius = capsuleRadius;
            CeilingReach = ceilingReach;
            MaxThickness = maxThickness;
            CapsuleMargin = capsuleMargin;
            BeamRays = beamRays;
        }

        /// <summary>
        /// The demo's: the Unity capsule (2 x 1), ceiling less than 3 times its height away, ceilings up
        /// to 2 m (floors between levels are 0.5; the rock, 5 or more) and a 5 cm margin.
        /// </summary>
        public static AscendRules Default =>
            new AscendRules(capsuleHeight: 2f, capsuleRadius: 0.5f, ceilingReach: 6f, maxThickness: 2f,
                capsuleMargin: 0.05f, beamRays: 8);
    }
}
