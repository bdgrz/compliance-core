using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.History;
using Badger.Features.AuditorRequests.Models;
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
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.AuditorRequests.Aggregates;
using Badger.Features.AuditorRequests.Events;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AuditorRequests.Processes;

/// <summary>
///     Verifies a receiver's proven source: the frozen resolution intent and authored decision are read from verified
///     immutable content, and the accepted resolution fact (or the terminal fact that ended it) is found on the
///     authoritative request. The source reference only names the fact; nothing the caller states is trusted until the
///     request confirms it.
/// </summary>
sealed class AuditorRequestResolutionVerifier(IAggregateReader reader, IDomainEventReader events,
    IImmutableContentStore content)
{
    /// <summary>Hydrates an owner from the authoritative streams.</summary>
    public ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate, CancellationToken ct)
        where TAggregate : Aggregate => reader.HydrateAsync(aggregate, ct);

    /// <summary>Verifies the accepted resolution named by <paramref name="source" />.</summary>
    public async ValueTask<AuditorRequestResolution> VerifyAcceptedAsync(NativeFactReference source,
        ImmutableContentRef intentReference, Uuid operationId, Uuid commandId, CancellationToken ct)
    {
        var resolution = await ReadAsync(source, intentReference, operationId, commandId, ct).ConfigureAwait(false);
        if (resolution.Error is not null)
            return resolution;
        var request = resolution.Request!;
        if (request.AcceptedResolution(operationId) is not { } accepted)
            return AuditorRequestResolution.Failed(Transient("The accepted resolution is not visible yet."));
        return source.Stream != request.Stream || accepted.Metadata.EventId != source.EventId ||
               accepted.Metadata.AggregateVersion != source.AggregateVersion || accepted.Intent != intentReference ||
               accepted.Generation != (long)resolution.Intent!.ParentGeneration
            ? AuditorRequestResolution.Failed(Permanent("The source is not the accepted resolution of this request."))
            : resolution;
    }

    /// <summary>Verifies the terminal fact (resolved or canceled) named by <paramref name="source" />.</summary>
    public async ValueTask<AuditorRequestResolution> VerifyTerminalAsync(NativeFactReference source,
        ImmutableContentRef intentReference, Uuid operationId, Uuid commandId, CancellationToken ct)
    {
        var resolution = await ReadAsync(source, intentReference, operationId, commandId, ct).ConfigureAwait(false);
        if (resolution.Error is not null)
            return resolution;
        var request = resolution.Request!;
        if (request.TerminalResolution(operationId) is not { } terminal)
            return AuditorRequestResolution.Failed(Transient("Neither the resolution nor its cancellation is visible yet."));
        var intent = terminal switch
        {
            AuditorRequestResolved resolved => resolved.Change,
            AuditorRequestResolutionCanceled canceled => canceled.Intent,
            _ => null,
        };
        return source.Stream != request.Stream || terminal.Metadata.EventId != source.EventId ||
               terminal.Metadata.AggregateVersion != source.AggregateVersion || intent != intentReference
            ? AuditorRequestResolution.Failed(Permanent("The source is not the terminal fact of this resolution."))
            : resolution;
    }

    async ValueTask<AuditorRequestResolution> ReadAsync(NativeFactReference source, ImmutableContentRef intentReference,
        Uuid operationId, Uuid commandId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(intentReference);
        if (!Uuid.TryParse(source.Stream.Realm, CultureInfo.InvariantCulture, out var tenant))
            return AuditorRequestResolution.Failed(Permanent("The resolution source is not a tenant request stream."));
        ClosureIntent intent;
        AuditorResolutionDecision decision;
        try
        {
            intent = await AuditorContent.ReadAsync<ClosureIntent>(content, tenant, intentReference, ct)
                .ConfigureAwait(false);
            decision = await AuditorContent.ReadAsync<AuditorResolutionDecision>(content, tenant, intent.AuthoredDecision,
                ct).ConfigureAwait(false);
        }
        catch (ImmutableContentUnavailableException exception)
        {
            return AuditorRequestResolution.Failed(Transient($"The frozen resolution cannot be verified: {exception.Message}"));
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return AuditorRequestResolution.Failed(Permanent($"The frozen resolution cannot be verified: {exception.Message}"));
        }

        if (intent.Header.RootOperationId != operationId || intent.ParentKind != ClosureParentKind.AuditorRequest ||
            intent.ParentId == Uuid.Empty || decision.ProgramId == Uuid.Empty || decision.DecisionId != operationId)
            return AuditorRequestResolution.Failed(Permanent("The command differs from the frozen resolution intent."));
        var request = await reader.HydrateAsync(new AuditorRequest(tenant, decision.ProgramId, intent.ParentId, commandId, operationId),
            ct).ConfigureAwait(false);
        try
        {
            var history = await AuditorRequestHistory.ReadAsync(events, request, ct).ConfigureAwait(false);
            var scoped = await AuditorCommands.TermsAsync(content, tenant, request, ct).ConfigureAwait(false);
            if (!scoped.IsSuccess)
                return AuditorRequestResolution.Failed(scoped.Error!);
            if (source.Stream != request.Stream || intent.Header.FirstOwner != request.Stream ||
                intent.Header.AffectedOwner != request.Stream || intent.Header.ExpectedRevisionOwner != request.Stream)
                return AuditorRequestResolution.Failed(Permanent("The resolution differs from its exact native first owner."));
            if (history.AcceptedResolution(operationId) is { } admission &&
                (admission.Intent != intentReference || admission.Generation != (long)intent.ParentGeneration ||
                intent.Header.OriginalActor != admission.Operation.Actor ||
                intent.Header.AuthoredIntentSha256 != admission.Operation.AuthoredIntentSha256 ||
                intent.Header.OriginalExpectedRevision != admission.Operation.OriginalExpectedRevision))
                return AuditorRequestResolution.Failed(Permanent("The resolution intent differs from its original native admission."));
            if (history.AcceptedResolution(operationId) is { } accepted)
            {
                var named = decision.ResponseIds.ToHashSet();
                var admitted = history.Facts.TakeWhile(fact => fact.Metadata.EventId != accepted.Metadata.EventId).ToArray();
                if (!await OmissionsAreSettledAsync(tenant, decision.ProgramId, request.Id, named,
                        admitted.OfType<AuditorResponseAdmitted>().ToArray(), ct).ConfigureAwait(false))
                    return AuditorRequestResolution.Failed(Permanent(
                        "The frozen resolution omits a response that was neither discarded nor superseded."));
                var expected = admitted.Where(fact => fact is not AuditorResponseAdmitted response ||
                        named.Contains(response.Operation.LogicalId))
                    .Select(fact => fact switch
                    {
                        AuditorResponseAdmitted response => new AdmittedRequestChild(response.Operation.LogicalId,
                            AdmittedRequestChildKind.Response, NativeFactReference.Of(request.Stream, response)),
                        AuditorCommentAdmitted comment => new AdmittedRequestChild(comment.Operation.LogicalId,
                            AdmittedRequestChildKind.Comment, NativeFactReference.Of(request.Stream, comment)),
                        AuditorSampleSelectionAdmitted selection => new AdmittedRequestChild(selection.Operation.LogicalId,
                            AdmittedRequestChildKind.SampleSelection, NativeFactReference.Of(request.Stream, selection)),
                        _ => null,
                    }).OfType<AdmittedRequestChild>().ToArray();
                var actual = await AuditorRequestResolutionProofs.ChildrenAsync(content, tenant, intent, ct).ConfigureAwait(false);
                var expectedResponses = expected.Where(static child => child.Kind == AdmittedRequestChildKind.Response)
                    .Select(static child => child.ChildId).ToHashSet();
                var uses = await ImmutableSelectionManifests.ReadAsync<SourceUseRequirement>(content, tenant.ToString(),
                    intent.SourceUses, ct).ConfigureAwait(false);
                if (actual.Count != expected.Length || !actual.ToHashSet().SetEquals(expected) ||
                    expectedResponses.Count == 0 || decision.ResponseIds.Count != expectedResponses.Count ||
                    !expectedResponses.SetEquals(decision.ResponseIds) || uses.Count != expectedResponses.Count ||
                    uses.Select(static use => use.SourceOwner).Distinct().Count() != uses.Count ||
                    uses.Any(use => use.Purpose != SourceUsePurpose.RequestResolution || use.ResourceRevision != 0 ||
                        expected.All(child => child.Kind != AdmittedRequestChildKind.Response ||
                            new AuditorResponse(tenant, decision.ProgramId, request.Id, child.ChildId).Stream != use.SourceOwner ||
                            child.Admission != use.ContentEvent)))
                    return AuditorRequestResolution.Failed(Permanent("The frozen resolution omits or substitutes an exact admitted child or response use."));
            }
            return new AuditorRequestResolution(null, request, intent, decision, tenant, history);
        }
        catch (ImmutableContentIntegrityException error)
        {
            return AuditorRequestResolution.Failed(new RequestError(RequestErrorKind.Conflict,
                $"The exact request history cannot be verified: {error.Message}", error is ImmutableContentUnavailableException));
        }
    }

    /// <summary>
    ///     True when every admitted response the resolution does not name was discarded, or is superseded by a response
    ///     the resolution names or by another omitted response that still stands.
    /// </summary>
    async ValueTask<bool> OmissionsAreSettledAsync(Uuid tenant, Uuid programId, Uuid requestId, HashSet<Uuid> named,
        IReadOnlyList<AuditorResponseAdmitted> admitted, CancellationToken ct)
    {
        var standing = new HashSet<Uuid>();
        foreach (var omitted in admitted.Select(static fact => fact.Operation.LogicalId).Where(id => !named.Contains(id)))
        {
            var owner = await reader.HydrateAsync(new AuditorResponse(tenant, programId, requestId, omitted), ct)
                .ConfigureAwait(false);
            if (!owner.IsDiscarded)
                standing.Add(omitted);
        }

        return standing.All(id => admitted.Any(fact => fact.SupersedesResponseId == id &&
            (named.Contains(fact.Operation.LogicalId) || standing.Contains(fact.Operation.LogicalId))));
    }

    static RequestError Permanent(string message) => new(RequestErrorKind.Conflict, message, false);

    static RequestError Transient(string message) => new(RequestErrorKind.Conflict, message, true);
}
