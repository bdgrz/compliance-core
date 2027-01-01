using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceFacts.Services;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.Providers.Projections;
namespace Badger.Features.AccessControl.Reactors;
/// <summary>
///     Starts <c>ProfessionalDutyChangeProcess</c> from a committed change root fact. The process record, with its
///     frozen target, exists before the source checkpoint advances; the sweep resumes it if this reactor stops.
/// </summary>
sealed partial class ProfessionalDutyChangeReactor(ProcessRootReaction process, IImmutableContentStore content, IRequestBus bus, ISourceFactResolver sources,
    ProfessionalDutyChangeVerifier verifier)
    : IReactor,
        IReactorHandler<ProfessionalDutyChangeAccepted>
{
    public const string WorkloadName = "ProfessionalDutyChangeV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<ProfessionalDutyChangeAccepted> context, CancellationToken ct)
    {
        if (!Uuid.TryParse(context.Source.Stream.Resource, null, out var id) ||
            context.Trigger.Metadata is null || context.Trigger.Metadata.AggregateId != id ||
            context.Trigger.Operation.Owner != context.Source.Stream)
            throw new SourceFactVerificationException("A designation reaction requires its exact native owner checkpoint.");
        var (_, actual, _) = await SourceFactProofs.BuildAsync<ProfessionalDutyChangeAccepted>(sources, content,
            ProfessionalDutyContent.Realm, NativeFactReference.Of(context.Source.Stream, context.Trigger),
            context.Source.ResourceOffset, ct).ConfigureAwait(false);
        if (actual.Metadata != context.Trigger.Metadata || ContentDigest.Sha256(actual, typeof(ProfessionalDutyChangeAccepted)) !=
            ContentDigest.Sha256(context.Trigger, typeof(ProfessionalDutyChangeAccepted)))
            throw new SourceFactVerificationException("The designation trigger differs from its actual committed payload and complete metadata.");
        var verified = await verifier.VerifyAsync(NativeFactReference.Of(context.Source.Stream, context.Trigger),
            context.Trigger.Intent, context.Trigger.Operation.RootOperationId, context.Trigger.Operation.LogicalId, ct)
            .ConfigureAwait(false);
        if (verified.Error is not null)
            throw new ReactionCommandFailedException(verified.Error);
        ProfessionalDutyChangeIntent intent;
        VerifiedFirmProfessionalDutyAssertion evidence;
        try
        {
            intent = await ProfessionalDutyContent.ReadIntentAsync(content, context.Trigger.Intent, ct)
                .ConfigureAwait(false);
            evidence = await ProfessionalDutyContent.ReadVerifiedScopeAsync(content, intent.VerifiedScope, ct)
                .ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                $"The frozen change cannot be verified: {exception.Message}", exception is ImmutableContentUnavailableException));
        }

        var record = await process.StartAsync(ProfessionalDutyEffects.ProcessName, context, context.Trigger.Intent,
            [ProfessionalDutyTarget.For(intent, evidence).ToString()], $"reactor:{WorkloadName}", ct)
            .ConfigureAwait(false);
        // A process is keyed by the signed assertion identity. A record that belongs to another accepted change of
        // the same identity means this change can never be claimed: reject it so it does not stay pending.
        if (record.Source.EventId == context.Trigger.Metadata.EventId)
            return Result.Success;
        var rejected = await bus.SendAsync(new RejectProfessionalDutyChange(ProfessionalDutyEffects.ReceiverCommandId(
            context.Trigger.Metadata.EventId, nameof(RejectProfessionalDutyChange), null, intent.Header.Episode),
            intent.VerifiedAssertionId, context.Source.Stream, ProfessionalDutyEffects.Generation, 0,
            context.Trigger.Intent), context, ct).ConfigureAwait(false);
        if (!rejected.IsSuccess)
            throw new ReactionCommandFailedException(rejected.Error!);
        return Result.Success;
    }
}
