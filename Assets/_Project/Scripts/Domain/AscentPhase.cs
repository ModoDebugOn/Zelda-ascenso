namespace Ascend.Domain
{
    /// <summary>Where an ascent is. The noclip skips preparation and exit (they last 0).</summary>
    public enum AscentPhase
    {
        /// <summary>Still, raising the arm before rising.</summary>
        Preparing,

        /// <summary>Crossing the ceiling at constant speed.</summary>
        Rising,

        /// <summary>The hop when coming out through the top face.</summary>
        Exiting,

        /// <summary>Done: the feet at the destination.</summary>
        Finished,
    }
}
