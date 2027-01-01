using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.PolicyDistribution.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.PolicyDistribution.Aggregates;
using Badger.Features.PolicyDistribution.Events;
namespace Badger.Features.PolicyDistribution.Reactors;
/// <summary>
///     Starts <c>PolicyCampaignClosureProcess</c> from a committed closure acceptance. The process record, with the
///     complete canonical participant list of the frozen intent, exists before the source checkpoint advances; the
///     sweep resumes it if this reactor stops. A closure intent that cannot be read yet is transient: no record is
///     created from an unverified closure.
/// </summary>
sealed partial class PolicyCampaignClosureReactor(ProcessRootReaction process,
    IImmutableContentStore content)
    : IReactor,
        IReactorHandler<PolicyCampaignClosureAccepted>
{
    public const string WorkloadName = "PolicyCampaignClosureV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<PolicyCampaignClosureAccepted> context, CancellationToken ct)
    {
        IReadOnlyList<ClosureParticipant> participants;
        try
        {
            var tenantId = PolicyCampaignContent.ParseTenant(context.Source.Stream.Realm);
            var intent = await PolicyCampaignContent.ReadAsync<ClosureIntent>(content, tenantId,
                context.Trigger.Intent, ct).ConfigureAwait(false);
            participants = await ClosureParticipant.ReadAsync(content, tenantId, intent, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                $"The closure intent cannot be verified yet: {exception.Message}", true));
        }

        _ = await process.StartAsync(PolicyCampaignClosureEffects.ProcessName, context, context.Trigger.Intent,
            participants.Select(static participant => participant.Target), $"reactor:{WorkloadName}", ct)
            .ConfigureAwait(false);
        return Result.Success;
    }
}
