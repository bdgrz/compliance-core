using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AuditorRequests.Aggregates;
using Badger.Features.AuditorRequests.Events;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceUse.Handlers;
namespace Badger.Features.AuditorRequests.Projections;

/// <summary>A verified, transient request history and admission certificate at one exact committed owner cut.</summary>
public sealed class AuditorRequestHistorySnapshot
{
    readonly EventStreamAddress _stream;
    readonly ulong _version;
    readonly ulong _position;
    readonly string? _latestSha256;
    readonly string _prefixDigest;

    internal AuditorRequestHistorySnapshot(AuditorRequest owner, IReadOnlyList<DomainEvent> facts)
    {
        _stream = owner.Stream;
        _prefixDigest = owner.ReplayCut.Digest;
        _version = owner.Version;
        _position = owner.CommittedStreamPosition;
        _latestSha256 = owner.Latest is { } latest ? ContentDigest.Sha256(latest, latest.GetType()) : null;
        Facts = Array.AsReadOnly(facts.ToArray());
        Responses = Array.AsReadOnly(facts.OfType<AuditorResponseAdmitted>().ToArray());
        Comments = Array.AsReadOnly(facts.OfType<AuditorCommentAdmitted>().ToArray());
        Selections = Array.AsReadOnly(facts.OfType<AuditorSampleSelectionAdmitted>().ToArray());
        ResolutionHistory = Array.AsReadOnly(facts.OfType<AuditorRequestResolved>().ToArray());
    }

    public IReadOnlyList<DomainEvent> Facts { get; }
    public IReadOnlyList<AuditorResponseAdmitted> Responses { get; }
    public IReadOnlyList<AuditorCommentAdmitted> Comments { get; }
    public IReadOnlyList<AuditorSampleSelectionAdmitted> Selections { get; }
    public IReadOnlyList<AuditorRequestResolved> ResolutionHistory { get; }
    public AuditorRequestResolutionAccepted? AcceptedResolution(Uuid id) => Facts.OfType<AuditorRequestResolutionAccepted>()
        .SingleOrDefault(fact => fact.Operation.RootOperationId == id);
    public DomainEvent? TerminalResolution(Uuid id) => Facts.SingleOrDefault(fact =>
        fact is AuditorRequestResolved resolved && resolved.Operation.RootOperationId == id ||
        fact is AuditorRequestResolutionCanceled canceled && canceled.Operation.RootOperationId == id);
    public AuditorSampleSelectionAdmitted? Selection(Uuid id) => Selections.SingleOrDefault(fact => fact.Operation.LogicalId == id);
    public DomainEvent? FactById(Uuid id) => Facts.SingleOrDefault(fact => fact.Metadata.EventId == id);

    /// <summary>
    ///     The responses a resolution must name: every admitted response that was not discarded and that no other response
    ///     answers in place of. A discarded response supersedes nothing, so the one it named is current again.
    /// </summary>
    public IReadOnlyList<AuditorResponseAdmitted> CurrentResponses(IReadOnlySet<Uuid> discarded)
    {
        ArgumentNullException.ThrowIfNull(discarded);
        var standing = Responses.Where(fact => !discarded.Contains(fact.Operation.LogicalId)).ToArray();
        var superseded = standing.Select(static fact => fact.SupersedesResponseId).OfType<Uuid>().ToHashSet();
        return Array.AsReadOnly(standing.Where(fact => !superseded.Contains(fact.Operation.LogicalId)).ToArray());
    }

    internal Result ValidateSupersededResponse(AuditorRequest owner, Uuid? supersedesId)
    {
        if (!Matches(owner))
            return Stale();
        return supersedesId is { } prior && Responses.All(fact => fact.Operation.LogicalId != prior)
            ? Result.Failure(new RequestError(RequestErrorKind.NotFound, "The superseded response was not found on this request."))
            : Result.Success;
    }

    internal Result ValidateResponses(AuditorRequest owner, IReadOnlyCollection<Uuid> ids, IReadOnlySet<Uuid> discarded)
    {
        if (!Matches(owner))
            return Stale();
        var current = CurrentResponses(discarded).Select(static fact => fact.Operation.LogicalId).ToHashSet();
        return current.Count == 0 || ids.Count != current.Count || !current.SetEquals(ids)
            ? Conflict("A resolution must name exactly every current response, and at least one response must exist.")
            : Result.Success;
    }

    internal Result ValidateSelection(AuditorRequest owner, Uuid selectionId, Uuid? supersedesId, Uuid populationId,
        int populationVersion)
    {
        if (!Matches(owner))
            return Stale();
        if (Selection(selectionId) is not null)
            return Conflict("A sample selection identity cannot be reused.");
        if (supersedesId is null)
            return Result.Success;
        if (Selection(supersedesId.Value) is not { } prior)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound, "The sample selection to amend was not found."));
        return prior.PopulationId != populationId || populationVersion <= prior.PopulationVersion
            ? Conflict("An amended selection must bind a later version of the same audit population.")
            : Result.Success;
    }

    bool Matches(AuditorRequest owner) => owner.Stream == _stream && owner.Version == _version &&
        owner.CommittedStreamPosition == _position && owner.ReplayCut.Digest == _prefixDigest && _latestSha256 == (owner.Latest is { } latest
            ? ContentDigest.Sha256(latest, latest.GetType()) : null);
    static Result Stale() => Result.Failure(new RequestError(RequestErrorKind.Conflict,
        "The verified request history no longer matches its admission cut; retry.", true));
    static Result Conflict(string message) => Result.Failure(new RequestError(RequestErrorKind.Conflict, message));
}
