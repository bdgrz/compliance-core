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
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Services;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Events;
namespace Badger.Features.Remediation.Reactors;
/// <summary>
///     Starts <c>FindingClosureProcess</c> from a committed closure acceptance. The process record, with the complete
///     canonical action key list of the frozen manifest, exists before the source checkpoint advances; the sweep resumes
///     it if this reactor stops. A manifest that cannot be read yet is transient: no record is created from an
///     unverified closure.
/// </summary>
sealed partial class FindingClosureReactor(ProcessRootReaction process,
    IImmutableContentStore content, ISourceFactResolver sources)
    : IReactor,
        IReactorHandler<FindingClosureAccepted>
{
    public const string WorkloadName = "FindingClosureV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<FindingClosureAccepted> context, CancellationToken ct)
    {
        var accepted = context.Trigger;
        var sourceVerification = await FindingReactorSources.VerifyAsync(sources, content, context,
            accepted.Owner, ct)
            .ConfigureAwait(false);
        if (!sourceVerification.IsSuccess)
            return sourceVerification;
        var tenant = Uuid.Parse(context.Source.Stream.Realm, System.Globalization.CultureInfo.InvariantCulture);
        IReadOnlyList<AdmittedChild> children;
        ClosureIntent intent;
        ClosureDecision decision;
        try
        {
            intent = await FindingContent.ReadAsync<ClosureIntent>(content, tenant, accepted.Intent, ct)
                .ConfigureAwait(false);
            decision = await FindingContent.ReadAsync<ClosureDecision>(content, tenant, intent.AuthoredDecision, ct)
                .ConfigureAwait(false);
            children = await ImmutableSelectionManifests.ReadAsync<AdmittedChild>(content, tenant.ToString(),
                intent.AdmittedChildren, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                $"The frozen closure cannot be verified: {exception.Message}", exception is ImmutableContentUnavailableException));
        }

        _ = await process.StartAsync(FindingClosureEffects.ProcessName, context, accepted.Intent,
            children.Select(child => FindingClosureEffects.ActionKey(tenant, decision.ProgramId, intent.ParentId,
                child.ChildId)), $"reactor:{WorkloadName}", ct).ConfigureAwait(false);
        return Result.Success;
    }
}
