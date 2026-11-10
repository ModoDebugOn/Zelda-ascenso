namespace Ascend.Domain
{
    /// <summary>Where an Ascend that fails is: it tries, hits the failure reason and returns to the ground.</summary>
    public enum AttemptPhase
    {
        /// <summary>Still, raising the arm (just like a good ascent: it isn't yet known that it will fail).</summary>
        Preparing,

        /// <summary>Rising as far as it gets: a hop in the air, sunk into the ceiling or with the head peeking out.</summary>
        Rising,

        /// <summary>At the top for a moment: stuck in the ceiling or seeing that it doesn't fit above.</summary>
        Holding,

        /// <summary>Back to the ground: it falls, the ceiling ejects it or it goes back the way it came.</summary>
        Descending,

        /// <summary>Done: the feet where it started.</summary>
        Finished,
    }
}
