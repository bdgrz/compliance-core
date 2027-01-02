using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Services;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Workforce.Contracts;
using Badger.Features.Workforce.History;
using Badger.Features.Workforce.Models;
using Badger.Features.Workforce.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Workforce.Events;
using Badger.Features.Workforce.Commands;
using Badger.Features.AccessControl.Events;
namespace Badger.Features.Workforce.Aggregates;

/// <summary>One native person: bounded current header/reference and one selected receipt; full values/history are external.</summary>
public sealed class Person : Aggregate
{
    bool _emitting;
    readonly List<PersonMemberLink> _memberLinks = [];
    public Person(Uuid tenantId, Uuid personId, Uuid selectedLogicalId = default)
        : base(personId, new EventStreamAddress(tenantId.ToString(), "people", personId.ToString()))
    {
        TenantId = tenantId;
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<PersonRecorded>(fact => Header = new PersonHeader(TenantId, Id, 1,
            PersonContent.ValuesSha256(fact.DisplayName, fact.WorkEmail, fact.PersonalContact), fact.Actor, fact.ChangedAt));
        On<PersonRevised>(fact => Header = Header! with
        {
            Revision = fact.Revision,
            ValuesSha256 = PersonContent.ValuesSha256(fact.DisplayName, fact.WorkEmail, fact.PersonalContact),
            LastChangedBy = fact.Actor,
            LastChangedAt = fact.ChangedAt,
        });
        On<PersonRegistrationRecorded>(ObserveNative);
        On<PersonDetailsRevised>(ObserveNative);
        On<PersonDetailsChanged>(ObserveNative);
        On<PersonLinkedToMember>(fact =>
        {
            ObserveNative(fact);
            _memberLinks.Add(fact.Link);
        });
        On<PersonUnlinkedFromMember>(fact =>
        {
            ObserveNative(fact);
            _ = _memberLinks.Remove(fact.Link);
        });
    }
    public Uuid TenantId { get; }
    public NativeAcceptance Acceptance { get; }
    public PersonHeader? Header { get; private set; }
    public ImmutableContentRef? CurrentContent { get; private set; }
    public bool IsCreated => Header is not null;
    public long Revision => Header?.Revision ?? 0;
    /// <summary>Every current member link. A person can hold several, so callers match any of them.</summary>
    public IReadOnlyList<PersonMemberLink> MemberLinks => _memberLinks;
    public IReadOnlyList<Uuid> LinkedUserIds => Sorted(_memberLinks.Select(static link => link.UserId));
    public IReadOnlyList<Uuid> LinkedMemberIds => Sorted(_memberLinks.Select(static link => link.MemberId));
    public bool IsLinkedTo(Uuid userId) => userId != Uuid.Empty && _memberLinks.Exists(link => link.UserId == userId);
    internal NativeReplayCommitment ReplayCut { get; } = new();
    public Result Append(PersonPrepared prepared, OperationProvenance operation, ImmutableContentRef frozen,
        VerifiedSourceProof<MemberPersonLinkAdmitted>? admission = null)
    {
        if (operation.CommandKind == nameof(LinkPersonToMember) &&
            (admission is null || prepared.Mutation.MemberLink is not { } link || admission.Facts.TenantId != TenantId ||
                admission.Facts.PersonId != Id || admission.Facts.UserId != link.UserId || admission.Facts.MemberId != link.MemberId ||
                admission.Facts.LinkId != operation.LogicalId || admission.Facts.LinkId != link.LinkId ||
                admission.Facts.Generation != link.Generation || admission.EventId != link.AdmissionEventId ||
                admission.Source != Member.ForVerification(TenantId, link.MemberId).Stream))
            return Result.Failure(new RequestError(RequestErrorKind.Conflict, "The person link requires its exact authoritative Member admission."));
        var ready = ReplayCut.Require(this, Acceptance, operation);
        if (!ready.IsSuccess)
            return ready;
        if (prepared.Version != Version || prepared.Position != CommittedStreamPosition || prepared.PrefixSha256 != ReplayCut.Digest || prepared.MetadataSha256 != ReplayCut.MetadataDigest ||
            prepared.Before != Header || prepared.BeforeContent != CurrentContent || !PersonContent.Verify(prepared, operation))
            return Result.Failure(new RequestError(RequestErrorKind.Conflict, "The exact prepared person values or native prefix changed.", true));
        var fact = PersonContent.Fact(prepared, operation, frozen);
        if (PersonHistory.NativeRefusal(TenantId, Id, Stream, Header, fact) is { } refusal)
            return Result.Failure(new RequestError(RequestErrorKind.Validation, refusal));
        _emitting = true;
        try
        { RaiseEvent(fact); }
        finally { _emitting = false; }
        return Result.Success;
    }
    void ObserveNative<T>(T value) where T : DomainEvent, IPersonNativeFact
    {
        Header = value.Header;
        CurrentContent = value.Content;
        Acceptance.Observe(value);
    }
    static Uuid[] Sorted(IEnumerable<Uuid> ids) => [.. ids.OrderBy(static id => id.ToString(), StringComparer.Ordinal)];
    protected override void Apply(DomainEvent ev)
    {
        if (!ev.Metadata.IsAudit)
            ReplayCut.Observe(ev, _emitting);
        base.Apply(ev);
    }
}
