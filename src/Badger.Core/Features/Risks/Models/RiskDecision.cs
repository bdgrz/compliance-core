using Cntryl.Portia;
using Badger.Features.Risks.Events;
namespace Badger.Features.Risks.Models;

/// <summary>One requested risk decision and the evaluation fact that recorded or canceled it, once it exists.</summary>
public sealed record RiskDecision(RiskDecisionRequested Requested, DomainEvent? Outcome)
{
    /// <summary>The decision kind of a residual assessment.</summary>
    public const string ResidualAssessment = "residual_assessment";

    /// <summary>The decision kind of a risk acceptance.</summary>
    public const string Acceptance = "acceptance";

    /// <summary>The identity of the decision: the command that requested it.</summary>
    public Uuid DecisionId => Requested.Operation.LogicalId;

    /// <summary>The cancellation, when the decision was refused.</summary>
    public RiskDecisionCanceled? Canceled => Outcome as RiskDecisionCanceled;

    /// <summary>The public status of the decision.</summary>
    public RiskDecisionStatusView ToView() => new(DecisionId, Requested.Decision,
        Outcome is null ? "pending" : Canceled is null ? "recorded" : "refused", Canceled?.Reason,
        Requested.Operation.Actor, Requested.Operation.AcceptedAt);
}
