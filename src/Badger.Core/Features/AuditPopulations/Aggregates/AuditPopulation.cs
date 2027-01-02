using Badger.Execution.Persistence;
using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Contracts;
using Badger.Features.AuditPopulations.History;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditPopulations.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Services;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AuditPopulations.Events;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AuditPopulations.Aggregates;

/// <summary>Current bounded authority and one selected receipt; complete reconciliation lives outside this command owner.</summary>
public sealed class AuditPopulation : Aggregate
{
    readonly Uuid _tenantId;
    readonly Uuid _programId;
    bool _emitting;
    public AuditPopulation(Uuid tenantId, Uuid programId, Uuid populationId, Uuid selectedCommandId = default)
        : base(populationId, new EventStreamAddress(tenantId.ToString(), "audit-populations", populationId.ToString()))
    {
        _tenantId = tenantId;
        _programId = programId;
        Acceptance = new NativeAcceptance(selectedCommandId);
        On<AuditPopulationDefined>(fact => ObserveLegacy(fact.State));
        On<AuditPopulationDefinitionRevised>(fact => ObserveLegacy(fact.State));
        On<AuditPopulationGenerated>(fact => ObserveLegacy(fact.State));
        On<AuditPopulationFactRecorded>(fact => ObserveLegacy(fact.State));
        On<AuditPopulationRowClassified>(fact => ObserveLegacy(fact.State));
        On<AuditPopulationReconciled>(fact => ObserveLegacy(fact.State));
        On<AuditPopulationAmended>(fact => ObserveLegacy(fact.State));
        On<AuditPopulationFrozen>(fact => ObserveLegacy(fact.State));
        On<AuditPopulationExportGenerated>(fact => ObserveLegacy(fact.State));
        On<AuditPopulationDefinedV3>(ObserveCurrent);
        On<AuditPopulationDefinedV4>(ObserveCurrent);
        On<AuditPopulationDefinitionRevisedV2>(ObserveCurrent);
        On<AuditPopulationGeneratedV3>(ObserveCurrent);
        On<AuditPopulationGeneratedV4>(ObserveCurrent);
        On<AuditPopulationFactRecordedV3>(ObserveCurrent);
        On<AuditPopulationRowClassifiedV3>(ObserveCurrent);
        On<AuditPopulationReconciledV3>(ObserveCurrent);
        On<AuditPopulationAmendedV3>(ObserveCurrent);
        On<AuditPopulationFrozenV3>(ObserveCurrent);
        On<AuditPopulationExportGeneratedV3>(ObserveCurrent);
    }
    public Uuid TenantId => _tenantId;
    public Uuid ProgramId => _programId;
    public long Revision => Header?.Revision ?? 0;
    public AuditPopulationHeader? Header { get; private set; }
    public ImmutableContentRef? CurrentContent { get; private set; }
    internal NativeAcceptance Acceptance { get; }
    internal AuditPopulationReplayCut ReplayCut { get; } = new();

    internal Result AppendGeneration(AuditPopulationHeader header, ImmutableContentRef body,
        ImmutableContentRef command, ImmutableContentRef sources,
        Badger.Features.NativeOperations.Models.OperationProvenance operation,
        ImmutableContentRef first, ImmutableContentRef result, AuditPopulationPreparedCut cut) =>
        Append(new AuditPopulationGeneratedV4(_tenantId, _programId, Id, header, body, command,
            sources, operation, first, result), cut);

    internal Result AppendDefinition(AuditPopulationHeader header, ImmutableContentRef body,
        ImmutableContentRef command, ImmutableContentRef sources,
        Badger.Features.NativeOperations.Models.OperationProvenance operation,
        ImmutableContentRef first, ImmutableContentRef result, AuditPopulationPreparedCut cut) =>
        Append(new AuditPopulationDefinedV4(_tenantId, _programId, Id, header, body, command,
            sources, operation, first, result), cut);

    internal Result Append(DomainEvent fact, AuditPopulationPreparedCut cut)
    {
        var verified = ReplayCut.Require(this);
        if (!verified.IsSuccess)
            return verified;
        if (cut != AuditPopulationPreparedCut.Of(this) || fact is not IAuditPopulationStateFact current ||
            current.CurrentContent.Schema != AuditPopulationContent.StateSchema ||
            current.Header.Revision != Revision + 1 || DomainEventPayload.Size(fact) > DomainEventPayload.MaximumBytes)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The population append requires the exact finalized current content and target cut.", true));
        if (!IsOwnHeader(current.Header))
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The population header must name this exact population, its closed period and an attributed actor."));
        if (fact is IAuditPopulationNativeFact native && (native.Operation is null ||
            native.Operation.AuthoredIntentSha256 is not { Length: 64 } ||
            native.Operation.LogicalId != Acceptance.SelectedLogicalId || Acceptance.SelectedFact is not null ||
            !NativeOwnerHistory.IsOwnRoot(this, native.Operation, AuditPopulationContent.CommandKind(fact),
                fact is AuditPopulationRowClassifiedV3 or AuditPopulationGeneratedV4 or AuditPopulationDefinedV4 ? null : (ulong)Revision) ||
            native.FirstResponse is null || native.OperationResult?.Schema != "mutation-result-content.v1"))
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The population decision requires its exact selected native operation and original Unit result."));
        _emitting = true;
        try
        { RaiseEvent(fact); }
        finally { _emitting = false; }
        return Result.Success;
    }

    void ObserveLegacy(AuditPopulationView state)
    {
        Header = AuditPopulationContent.Header(state);
        CurrentContent = null;
    }
    void ObserveCurrent<T>(T fact) where T : DomainEvent, IAuditPopulationStateFact
    {
        Header = fact.Header;
        CurrentContent = fact.CurrentContent;
        if (fact is IAuditPopulationNativeFact)
            Acceptance.Observe(fact);
    }
    bool IsOwnHeader(AuditPopulationHeader header) => header.TenantId == _tenantId && header.ProgramId == _programId &&
        header.PopulationId == Id && header.DefinitionId != Uuid.Empty && header.PeriodId != Uuid.Empty &&
        header.ExaminationId != Uuid.Empty && header.CloseSnapshotId != Uuid.Empty &&
        header.CloseSnapshotSha256 is { Length: 64 } && header.ActorMemberId != Uuid.Empty &&
        !string.IsNullOrWhiteSpace(header.ActorDisplay) && header.UpdatedAt != default;
    protected override void Apply(DomainEvent ev)
    {
        base.Apply(ev);
        ReplayCut.Observe(ev, _emitting);
    }
}
