using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.PolicyDistribution.Projections;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Events;
namespace Badger.Features.PolicyDistribution.Rules;

/// <summary>
///     A closure operation as its authoritative owner says it is: the hydrated campaign, the accepted closure fact and
///     the frozen intent with its complete participants. A non-null <see cref="Error" /> is the transient or
///     permanent verification failure; nothing else is set then.
/// </summary>
sealed record PolicyCampaignClosure(PolicyCampaignSnapshot? Campaign, PolicyCampaignClosureAccepted? Accepted,
    ClosureIntent? Intent, IReadOnlyList<ClosureParticipant>? Participants, RequestError? Error)
{
    public static PolicyCampaignClosure Failed(RequestError error) => new(null, null, null, null, error);
}
