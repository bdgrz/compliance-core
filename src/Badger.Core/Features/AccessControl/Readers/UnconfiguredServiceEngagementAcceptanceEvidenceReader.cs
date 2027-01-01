using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Readers;

sealed class UnconfiguredServiceEngagementAcceptanceEvidenceReader : IServiceEngagementAcceptanceEvidenceReader
{
    public ValueTask<Result<ServiceEngagementAcceptanceEvidence>> ReadCurrentAsync(Uuid tenantId,
        Uuid engagementId, Uuid actorUserId, CancellationToken ct) => ValueTask.FromResult(
        Result<ServiceEngagementAcceptanceEvidence>.Failure(new RequestError(RequestErrorKind.Conflict,
            "Current engagement authority and ratified rules are unavailable; acceptance was not recorded.", true)));
}
