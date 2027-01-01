using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.Proofs.Models;
using Badger.Features.SourceUse.Models;
using Badger.Features.Content.Persistence;
namespace Badger.Features.AccessControl.Reactors;
/// <summary>
///     Starts <c>EngagementAcceptanceProcess</c> from a committed acceptance or staff assignment admission. The process
///     record, with its frozen intent and the canonical acquisition keys of its frozen manifests, exists before the
///     source checkpoint advances; the sweep resumes it if this reactor stops.
/// </summary>
sealed partial class EngagementAcceptanceReactor(ProcessRootReaction process,
    IImmutableContentStore content, ISourceFactResolver sources)
    : IReactor,
        IReactorHandler<ServiceEngagementAcceptanceRequested>,
        IReactorHandler<ServiceEngagementStaffAssignmentRequested>
{
    public const string WorkloadName = "EngagementAcceptanceV1";

    public ValueTask<Result> HandleAsync(IReactorContext<ServiceEngagementAcceptanceRequested> context, CancellationToken ct) =>
        VerifyAndStartAsync(context, context.Trigger, context.Trigger.Intent, ct);

    public ValueTask<Result> HandleAsync(IReactorContext<ServiceEngagementStaffAssignmentRequested> context,
        CancellationToken ct) => StartAsync(context, context.Trigger.Intent, ct);

    async ValueTask<Result> VerifyAndStartAsync<T>(IReactorContext context, T trigger, ImmutableContentRef intent, CancellationToken ct)
        where T : DomainEvent, Badger.Features.NativeOperations.Contracts.INativeOperationFact
    {
        await EngagementNativeSource.VerifyAsync(sources, content, context.Source.Stream,
            context.Source.ResourceOffset, trigger, ct).ConfigureAwait(false);
        var reactionOutcome1 = await StartAsync(context, intent, ct).ConfigureAwait(false);
        if (!reactionOutcome1.IsSuccess)
            return reactionOutcome1;
        return Result.Success;
    }

    async ValueTask<Result> StartAsync(IReactorContext context, ImmutableContentRef intentReference, CancellationToken ct)
    {
        IReadOnlyList<string> targets;
        try
        {
            var realm = context.Source.Stream.Realm;
            var intent = await content.ReadJsonAsync<EngagementIndependenceIntent>(realm, intentReference, ct)
                .ConfigureAwait(false);
            targets = EngagementAcceptanceProcess.Targets(
                await content.ReadSelectionAsync<SourceUseRequirement>(realm, intent.SourceUses, ct)
                    .ConfigureAwait(false),
                await content.ReadSelectionAsync<PracticeSubjectIntent>(realm, intent.Subjects, ct)
                    .ConfigureAwait(false));
        }
        catch (ImmutableContentIntegrityException exception)
        {
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                $"The frozen acceptance cannot be read yet: {exception.Message}", exception is ImmutableContentUnavailableException));
        }

        _ = await process.StartAsync(EngagementAcceptanceEffects.ProcessName, context, intentReference, targets,
            $"reactor:{WorkloadName}", ct).ConfigureAwait(false);
        return Result.Success;
    }
}
