using Cntryl.Portia;
namespace Badger.Features.Risks.Contracts;

/// <summary>
///     Marks the trusted internal receiver commands of <c>RiskDecisionProcess</c>: the uses a risk decision holds on
///     the risk method, the risk governance and a control treatment, and its completion or cancellation.
/// </summary>
public interface IRiskDecisionReceiver : IRequestBase
{
    /// <summary>The risk whose evaluation admitted the decision.</summary>
    Uuid RiskId { get; }
}
