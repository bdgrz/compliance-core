using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Providers.Handlers;
using Badger.Features.Risks.Aggregates;
namespace Badger.Features.Risks.Models;

/// <summary>
///     A verified completion review: the authoritative action, its frozen review intent and the authored decision.
///     Exactly one of <paramref name="Error" /> and the verified parts is set.
/// </summary>
public sealed record RiskActionReview(RequestError? Error, RiskTreatmentAction? Action,
    RiskActionCompletionReviewIntent? Intent, RiskActionReviewDecision? Decision, Uuid TenantId)
{
    /// <summary>A failed verification.</summary>
    public static RiskActionReview Failed(RequestError error) => new(error, null, null, null, Uuid.Empty);
}
