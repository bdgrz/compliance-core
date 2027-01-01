using System.Globalization;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Aggregates;
using Badger.Features.Programs.Commands;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Events;
using Badger.Features.Programs.History;
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Projections;
using Badger.Features.Programs.Rules;
using Badger.Features.Proofs.Models;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Cntryl.Portia;
namespace Badger.Features.Programs.Readers;

public sealed class ProgramReader(IAggregateReader reader, IDomainEventReader events, IImmutableContentStore content)
{
    public async Task<ProgramHistorySnapshot> HistoryAsync(Uuid tenantId, Uuid programId, CancellationToken ct = default)
    {
        var owner = await reader.HydrateAsync(new ComplianceProgram(tenantId, programId), ct).ConfigureAwait(false);
        return await ProgramHistory.ReadAsync(events, owner, ct).ConfigureAwait(false);
    }

    public async Task<ProgramRules> RulesAsync(Uuid tenantId, Uuid programId, CancellationToken ct = default)
    {
        var history = await HistoryAsync(tenantId, programId, ct).ConfigureAwait(false);
        var rules = new ProgramRules(tenantId, programId);
        foreach (var fact in history.Facts.OfType<IProgramFact>())
        {
            if (fact.ChangeCount == 0)
                continue;
            var member = Uuid.Parse(fact.Operation.Actor.Id, CultureInfo.InvariantCulture);
            var display = fact.Operation.Actor.Display;
            var authored = await ReadContentAsync(content, fact, ct).ConfigureAwait(false);
            var failure = fact switch
            {
                ProgramCreated created => rules.Create(authored.Name, authored.Plan, member, display, fact.Operation.AcceptedAt,
                    created.CriteriaEditionId),
                ProgramRevised revised => rules.Revise(revised.Revision - 1, authored.Name, authored.Plan, member, display, revised.ChangedAt),
                ProgramRenamed renamed => rules.Rename(renamed.Revision - 1, renamed.Name, member, display, renamed.ChangedAt),
                ProgramTargetsRevised targets => rules.ReviseTargets(targets.Revision - 1, targets.Plan, member, display, targets.ChangedAt),
                ProgramStageChanged stage => rules.ChangeStage(stage.Revision - 1, stage.Stage, stage.Support,
                    stage.Rationale, member, display, stage.ChangedAt),
                ProgramCriteriaEditionSelected selected => rules.SelectCriteriaEdition(selected.Revision - 1, selected.EditionId,
                    member, display, selected.ChangedAt),
                _ => throw new ImmutableContentIntegrityException("The program has another history fact kind."),
            };
            if (failure is not null)
                throw new ImmutableContentIntegrityException("The program authored value violates its recorded business transition.");
        }
        rules.ClearPendingChanges();
        return rules;
    }

    public static async Task<ProgramContent> ReadContentAsync(IImmutableContentStore content, IProgramFact fact,
        CancellationToken ct = default)
    {
        ProgramHistory.ValidateHeader(fact);
        var value = await ReadContentAsync(content, fact.TenantId, fact.Content, ct).ConfigureAwait(false);
        var expected = fact.Operation.OriginalExpectedRevision;
        var digest = fact switch
        {
            ProgramCreated created => AuthoredIntentDigest.Compute(new CreateProgram(fact.ProgramId, fact.TenantId,
                value.Name, value.Plan, created.CriteriaEditionId ?? Uuid.Empty)),
            ProgramRenamed renamed => AuthoredIntentDigest.Compute(new RenameProgram(fact.Operation.LogicalId, fact.TenantId,
                fact.ProgramId, (long)expected!.Value, renamed.Name)),
            ProgramTargetsRevised targets => AuthoredIntentDigest.Compute(new ReviseProgramTargets(fact.Operation.LogicalId,
                fact.TenantId, fact.ProgramId, (long)expected!.Value, targets.Plan)),
            ProgramStageChanged stage => AuthoredIntentDigest.Compute(new ChangeProgramStage(fact.Operation.LogicalId,
                fact.TenantId, fact.ProgramId, (long)expected!.Value, stage.Stage,
                new Badger.Features.NativeOperations.Models.NativeFactReference(stage.Support.Source.Source,
                    stage.Support.Source.EventId, stage.Support.Source.AggregateVersion),
                stage.Support.Source.ResourcePosition, stage.Rationale)),
            ProgramRevised => AuthoredIntentDigest.Compute(new ReviseProgram(fact.Operation.LogicalId, fact.TenantId, fact.ProgramId,
                (long)expected!.Value, value.Name, value.Plan)),
            ProgramCriteriaEditionSelected selected => AuthoredIntentDigest.Compute(new SelectProgramCriteriaEdition(fact.Operation.LogicalId,
                fact.TenantId, fact.ProgramId, (long)expected!.Value, selected.EditionId)),
            _ => throw new ImmutableContentIntegrityException("The program has another authored value kind."),
        };
        if (digest != fact.Operation.AuthoredIntentSha256)
            throw new ImmutableContentIntegrityException("The program authored value differs from its exact native command binding.");
        return value;
    }

    public static async Task<ProgramContent> ReadContentAsync(IImmutableContentStore content, Uuid tenantId,
        Badger.Features.Proofs.Models.ImmutableContentRef reference, CancellationToken ct = default)
    {
        if (reference.Schema != ProgramContent.Schema || reference.MediaType != ImmutableContentStoreExtensions.JsonMediaType)
            throw new ImmutableContentIntegrityException("The program authored value has another schema or media type.");
        var value = await content.ReadJsonAsync<ProgramContent>(tenantId.ToString(), reference, ct).ConfigureAwait(false);
        if (ProgramRules.Validate(value) is not null || value.Name != value.Name.Trim())
            throw new ImmutableContentIntegrityException("The program authored value is malformed or not canonical.");
        return value;
    }
}
