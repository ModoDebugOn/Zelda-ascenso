using System.Numerics;
using Ascend.Domain;

namespace Ascend.Application
{
    /// <summary>
    /// Who decides whether it can rise. The ascent is always the same; what changes is the mode:
    /// - The playable Ascend does the checks and can say no.
    /// - The debug noclip always says yes: it rises a fixed distance, no matter what's there.
    /// It is injected into whoever uses it, so switching from one to the other means changing the object passed in.
    /// </summary>
    public interface IAscendMode
    {
        /// <summary>Which mode it is (to show it on screen).</summary>
        AscendKind Kind { get; }

        /// <summary>Can it rise from these feet? If valid, it carries the destination.</summary>
        AscendEvaluation Evaluate(Vector3 feet);
    }
}
