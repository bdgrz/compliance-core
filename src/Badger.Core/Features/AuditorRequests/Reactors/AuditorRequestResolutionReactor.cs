using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditorRequests.Services;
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
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AuditorRequests.Aggregates;
using Badger.Features.AuditorRequests.Events;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
namespace Badger.Features.AuditorRequests.Reactors;
/// <summary>
///     Starts <c>AuditorRequestResolutionProcess</c> from a committed resolution acceptance. The process record, with the
///     complete canonical response key list of the frozen manifest, exists before the source checkpoint advances; the
///     sweep resumes it if this reactor stops. A manifest that cannot be read yet is transient: no record is created from
///     an unverified resolution.
/// </summary>
sealed partial class AuditorRequestResolutionReactor(ProcessRootReaction process,
    IImmutableContentStore content, ISourceFactResolver sources)
    : IReactor,
        IReactorHandler<AuditorRequestResolutionAccepted>
{
    public const string WorkloadName = "AuditorRequestResolutionV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<AuditorRequestResolutionAccepted> context, CancellationToken ct)
    {
        var accepted = context.Trigger;
        await AuditorRequestReactorSources.VerifyAsync(sources, content, context, accepted.Owner, ct)
            .ConfigureAwait(false);
        var tenant = Uuid.Parse(context.Source.Stream.Realm, CultureInfo.InvariantCulture);
        IReadOnlyList<AdmittedRequestChild> children;
        ClosureIntent intent;
        AuditorResolutionDecision decision;
        try
        {
            intent = await AuditorContent.ReadAsync<ClosureIntent>(content, tenant, accepted.Intent, ct)
                .ConfigureAwait(false);
            decision = await AuditorContent.ReadAsync<AuditorResolutionDecision>(content, tenant, intent.AuthoredDecision,
                ct).ConfigureAwait(false);
            children = await AuditorRequestResolutionProofs.ChildrenAsync(content, tenant, intent, ct)
                .ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                $"The frozen resolution cannot be verified: {exception.Message}", exception is ImmutableContentUnavailableException));
        }

        _ = await process.StartAsync(AuditorRequestResolutionEffects.ProcessName, context, accepted.Intent,
            AuditorRequestResolutionProcess.ResponseKeys(tenant, decision.ProgramId, intent.ParentId, children),
            $"reactor:{WorkloadName}", ct).ConfigureAwait(false);
        return Result.Success;
    }
}
