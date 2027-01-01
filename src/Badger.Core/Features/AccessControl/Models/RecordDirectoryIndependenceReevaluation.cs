using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Models;

/// <summary>
///     Internal source-verifying effect; neither a public request nor acceptance authority. It targets exactly one
///     engagement acceptance pair: the directory fan-out and discovery belong to the reconciliation reactors, never to
///     a tenant-wide mutation. <paramref name="CommandId" /> derives from the directory decision, the accepted fact and
///     the staff identity, so an exact redelivery is the same operation.
/// </summary>
[Discriminator("bdgrz.independence.record-directory-reevaluation", 1)]
sealed record RecordDirectoryIndependenceReevaluation(Uuid CommandId, Uuid TenantId,
    ulong DirectoryResourceOffset, Uuid DirectoryEventId, string DirectoryPayloadSha256,
    ulong AcceptanceResourceOffset, Uuid AcceptanceEventId, Uuid AcceptanceRequestId,
    string AcceptancePayloadSha256, Uuid StaffMemberId, Uuid UserId, Uuid EngagementId, long AcceptedServiceEpoch)
    : IRequest, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;

    /// <summary>The deterministic command id of the reevaluation of one accepted fact by one directory decision.</summary>
    public static Uuid CommandIdOf(Uuid directoryEventId, Uuid acceptanceEventId, Uuid staffMemberId, Uuid userId) =>
        Badger.Features.Kernel.Services.EffectIdentity.CommandId(directoryEventId,
            "RecordDirectoryIndependenceReevaluation", $"{acceptanceEventId}:{staffMemberId}:{userId}", null);
}
