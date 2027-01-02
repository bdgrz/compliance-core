using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Risks.Models;

/// <summary>
///     The governed workforce person accountable for a risk. The person need not sign in;
///     <c>LinkedMemberIds</c> holds every platform member the person was linked to when the owner was
///     assigned, used only for separation of duties and never as an access grant.
/// </summary>
public sealed record RiskOwnerView(Uuid PersonId, IReadOnlyList<Uuid> LinkedMemberIds, string Rationale,
    ActorReference AssignedBy, DateTimeOffset AssignedAt);
