using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Risks.Models;

/// <summary>
///     The latest requested residual assessment or acceptance of a risk. <paramref name="Decision" /> is
///     <c>residual_assessment</c> or <c>acceptance</c>; <paramref name="Status" /> is <c>pending</c>, <c>recorded</c> or
///     <c>refused</c>, and a refusal carries its <paramref name="Reason" />.
/// </summary>
public sealed record RiskDecisionStatusView(Uuid DecisionId, string Decision, string Status, string? Reason,
    ActorReference RequestedBy, DateTimeOffset RequestedAt);
