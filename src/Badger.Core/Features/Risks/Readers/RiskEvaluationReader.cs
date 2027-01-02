using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Contracts;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Projections;
using Badger.Features.Risks.Rules;
using Badger.Features.Risks.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Risks.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Content.Persistence;
using Badger.Features.Risks.Events;
namespace Badger.Features.Risks.Readers;
/// <summary>Reconstructs exact immutable evaluation history at one hydrated native owner cut.</summary>
public sealed class RiskEvaluationReader(IAggregateReader reader, IDomainEventReader events, IImmutableContentStore content)
{
    public async ValueTask<RiskEvaluationReadSnapshot> ReadAsync(Uuid tenant, Uuid risk, CancellationToken ct = default)
    {
        var owner = await reader.HydrateAsync(new RiskEvaluation(tenant, risk), ct).ConfigureAwait(false);
        return await ReadAsync(owner, owner.ProgramId, ct).ConfigureAwait(false);
    }
    public async ValueTask<RiskEvaluationReadSnapshot> ReadAsync(Uuid tenant, Uuid program, Uuid risk, CancellationToken ct = default)
    {
        var owner = await reader.HydrateAsync(new RiskEvaluation(tenant, risk), ct).ConfigureAwait(false);
        return await ReadAsync(owner, program, ct).ConfigureAwait(false);
    }
    public async ValueTask<RiskEvaluationRules> RulesAsync(Uuid tenant, Uuid risk, CancellationToken ct = default) =>
        (await ReadAsync(tenant, risk, ct).ConfigureAwait(false)).Rules;
    public async ValueTask<RiskEvaluationRules> RulesAsync(Uuid tenant, Uuid program, Uuid risk, CancellationToken ct = default) =>
        (await ReadAsync(tenant, program, risk, ct).ConfigureAwait(false)).Rules;
    public async ValueTask<RiskEvaluationHistoryEntryView> HistoryEntryAsync(DomainEvent fact, CancellationToken ct = default)
    {
        var native = RiskEvaluationNativeFact.Require(fact, true);
        var body = await RiskEvaluationContent.ReadMutationAsync(content, fact, ct).ConfigureAwait(false);
        if (!RiskEvaluationContent.InScope(body, native.Header))
            throw new ImmutableContentIntegrityException("The evaluation history body has another exact scope.");
        return new(native.TenantId, native.ProgramId, native.RiskId, native.Revision, body switch
        {
            RiskAssessmentRecordedBody => "assessment_recorded",
            RiskTreatmentChosenBody => "treatment_chosen",
            _ => "risk_accepted",
        }, (body as RiskAssessmentRecordedBody)?.Assessment, (body as RiskTreatmentChosenBody)?.Treatment,
            (body as RiskAcceptedBody)?.Acceptance, RiskEvaluationContent.Actor(body), RiskEvaluationContent.At(body));
    }
    internal async ValueTask ValidateFactAsync(DomainEvent value, CancellationToken ct)
    {
        var fact = RiskEvaluationNativeFact.Require(value, true);
        var snapshot = await ReadAsync(fact.TenantId, fact.ProgramId, fact.RiskId, ct).ConfigureAwait(false);
        if (snapshot.Owner.Header is not null && snapshot.ProgramId != fact.ProgramId)
            throw new ImmutableContentIntegrityException("The evaluation projection names another native program scope.");
        var stored = snapshot.Facts.SingleOrDefault(candidate => candidate is IRiskEvaluationFact native &&
            native.Revision == fact.Revision && native.NativeSequence == fact.NativeSequence)
            ?? throw new ImmutableContentUnavailableException("The exact evaluation projection source is not visible yet.");
        if (!RiskEvaluationNativeFact.SameSource(value, stored))
            throw new ImmutableContentIntegrityException("The projected evaluation differs from its exact committed native fact.");
    }
    internal async ValueTask<RiskEvaluationReadSnapshot> ReadAsync(RiskEvaluation owner, Uuid program, CancellationToken ct)
    {
        var rules = new RiskEvaluationRules(owner.TenantId, owner.Id);
        var facts = new List<DomainEvent>();
        if (owner.Header is null || owner.ProgramId != program)
            return new(owner, rules, facts);
        var sequence = 0L;
        var physicalOffset = 0UL;
        ulong? previousMetadataVersion = null;
        var logicalIds = new HashSet<Uuid>();
        var eventIds = new HashSet<Uuid>();
        IRiskEvaluationFact? last = null;
        await foreach (var record in events.ReadAsync(EventStreamPattern.ForPattern(owner.TenantId.ToString(), RiskEvaluation.Area,
            owner.Id.ToString()), EventCursor.Start, ct).ConfigureAwait(false))
        {
            if (record is null || record.Stream != owner.Stream || record.Event is null || record.ResourceOffset != physicalOffset)
                throw new ImmutableContentIntegrityException("The evaluation source carries another committed event stream.");
            var metadata = RiskEvaluationNativeFact.Metadata(record.Event);
            if (metadata.EventId == Uuid.Empty || metadata.AggregateId != owner.Id || !eventIds.Add(metadata.EventId))
                throw new ImmutableContentIntegrityException("The evaluation source carries another committed event identity.");
            if (metadata.OccurredOn == default || previousMetadataVersion is { } previous &&
                (metadata.AggregateVersion < previous || !metadata.IsAudit && metadata.AggregateVersion == previous))
                throw new ImmutableContentIntegrityException("The evaluation source metadata does not advance independently in physical record order.");
            previousMetadataVersion = metadata.AggregateVersion;
            physicalOffset = checked(physicalOffset + 1);
            if (metadata.IsAudit || record.Event is RiskDecisionRequested or RiskDecisionCanceled)
                continue;
            var fact = RiskEvaluationNativeFact.Require(record.Event, true);
            if (record.Stream != owner.Stream || fact.NativeSequence != sequence + 1 || fact.Revision != rules.Revision + 1 ||
                fact.TenantId != owner.TenantId || fact.ProgramId != program || fact.RiskId != owner.Id)
                throw new ImmutableContentIntegrityException("The evaluation history has another native sequence or exact owner scope.");
            if (fact.NativeSequence > owner.NativeSequence)
                break;
            if (!logicalIds.Add(fact.Operation.RootOperationId))
                throw new ImmutableContentIntegrityException("An evaluation logical command identity was accepted more than once.");
            var mutation = await RiskEvaluationContent.ReadMutationAsync(content, record.Event, ct).ConfigureAwait(false);
            var before = rules.ToView();
            var after = RiskEvaluationRules.FromView(before);
            after.Apply(mutation);
            var frozen = new FrozenRiskEvaluationMutation(before, after.ToView(), fact.Header, fact.ChangeContent, fact.CurrentAuthorityContent,
                mutation, fact.Operation.CommandKind);
            if (!RiskEvaluationContent.InScope(mutation, fact.Header) || !RiskEvaluationContent.BindingMatches(mutation, fact.Operation) || !RiskEvaluationContent.Verify(frozen) || RiskEvaluationContent.LogicalId(mutation) != fact.Operation.RootOperationId ||
                RiskEvaluationContent.Actor(mutation) != fact.Operation.Actor || RiskEvaluationContent.At(mutation) != fact.Operation.AcceptedAt ||
                fact.CurrentAuthorityContent.Schema != RiskEvaluationContent.AuthoritySchema)
                throw new ImmutableContentIntegrityException("The evaluation body differs from its exact native transition and actor.");
            var authority = await content.ReadJsonAsync<RiskEvaluationCurrentAuthority>(owner.TenantId.ToString(), fact.CurrentAuthorityContent, ct).ConfigureAwait(false);
            if (AuthoredIntentDigest.Compute(authority) != AuthoredIntentDigest.Compute(RiskEvaluationContent.Current(after.ToView())))
                throw new ImmutableContentIntegrityException("The evaluation current authority differs from its exact immutable source.");
            rules.Apply(mutation);
            facts.Add(record.Event);
            sequence = fact.NativeSequence;
            last = fact;
            if (sequence == owner.NativeSequence)
                break;
        }
        if (sequence != owner.NativeSequence || last is null)
            throw new ImmutableContentUnavailableException("The exact evaluation native source cut is not visible yet.");
        if (last.Header != owner.Header || last.CurrentAuthorityContent != owner.CurrentAuthority)
            throw new ImmutableContentIntegrityException("The evaluation read differs from its hydrated compact authority.");
        rules.ClearPendingChanges();
        rules.SourceNativeSequence = owner.NativeSequence;
        rules.SourcePhysicalPosition = owner.CommittedStreamPosition;
        return new(owner, rules, facts.AsReadOnly());
    }
}
