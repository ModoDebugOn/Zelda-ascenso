namespace Ascend.Domain
{
    /// <summary>The two ways of rising the demo compares.</summary>
    public enum AscendKind
    {
        /// <summary>The game's Ascend: it checks before rising and can say no.</summary>
        Playable,

        /// <summary>The developers' tool: it rises straight through everything, checking nothing.</summary>
        Noclip,
    }
}
