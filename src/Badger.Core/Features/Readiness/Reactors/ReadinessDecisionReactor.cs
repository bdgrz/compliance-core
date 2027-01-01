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
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Processes;
using Badger.Features.Readiness.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Readiness.Aggregates;
using Badger.Features.Readiness.Events;
using Badger.Features.Readiness.Models;
namespace Badger.Features.Readiness.Reactors;
/// <summary>
///     Starts <c>ReadinessDecisionProcess</c> from a committed readiness or Type I entry decision acceptance. The
///     process record, with the complete canonical gap plan key list of the frozen manifest, exists before the source
///     checkpoint advances; the sweep resumes it if this reactor stops. A manifest that cannot be read yet is
///     transient: no record is created from an unverified decision.
/// </summary>
sealed partial class ReadinessDecisionReactor(ProcessRootReaction process,
    IImmutableContentStore content)
    : IReactor,
        IReactorHandler<ReadinessDecisionAccepted>, IReactorHandler<TypeIEntryDecisionAccepted>
{
    public const string WorkloadName = "ReadinessDecisionV1";

    public ValueTask<Result> HandleAsync(IReactorContext<ReadinessDecisionAccepted> context, CancellationToken ct) =>
        StartAsync(context, context.Trigger.Intent, ct);

    public ValueTask<Result> HandleAsync(IReactorContext<TypeIEntryDecisionAccepted> context, CancellationToken ct) =>
        StartAsync(context, context.Trigger.Intent, ct);

    async ValueTask<Result> StartAsync(IReactorContext context, Proofs.Models.ImmutableContentRef intentReference, CancellationToken ct)
    {
        var tenant = Uuid.Parse(context.Source.Stream.Realm, System.Globalization.CultureInfo.InvariantCulture);
        IReadOnlyList<string> targets;
        try
        {
            var intent = await ReadinessContent.ReadAsync<ReadinessDecisionIntent>(content, tenant, intentReference, ct)
                .ConfigureAwait(false);
            targets = await ReadinessDecisionProcess.TargetsAsync(content, tenant, intent, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                $"The frozen decision cannot be verified: {exception.Message}", exception is ImmutableContentUnavailableException));
        }

        _ = await process.StartAsync(ReadinessEffects.DecisionProcessName, context, intentReference, targets,
            $"reactor:{WorkloadName}", ct).ConfigureAwait(false);
        return Result.Success;
    }
}
