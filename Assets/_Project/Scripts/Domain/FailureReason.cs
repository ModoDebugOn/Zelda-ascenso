namespace Ascend.Domain
{
    /// <summary>Why the Ascend can't be used from a spot (or <see cref="None"/> if it can).</summary>
    public enum FailureReason
    {
        /// <summary>It can rise.</summary>
        None,

        /// <summary>Some ray of the beam finds no ceiling within reach: there's nothing above, or only partly.</summary>
        NoCeiling,

        /// <summary>There's a ceiling, but its top face isn't found: it is thicker than the maximum.</summary>
        CeilingTooThick,

        /// <summary>The ceiling can be crossed, but the character doesn't fit above it.</summary>
        DoesNotFit,
    }
}
