using System.Globalization;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Aggregates;
using Badger.Features.Programs.Commands;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Events;
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Projections;
using Badger.Features.Programs.Rules;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Cntryl.Portia;
namespace Badger.Features.Programs.History;

/// <summary>Validates every native transition transiently before returning a bounded command owner or full read history.</summary>
public static class ProgramHistory
{
    public static async Task<ProgramHistorySnapshot> ReadAsync(IDomainEventReader events, ComplianceProgram owner,
        CancellationToken ct = default)
    {
        var facts = await NativeOwnerHistory.ReadAsync<DomainEvent>(events, owner, ct).ConfigureAwait(false);
        if (facts.Any(fact => fact is ProgramCreationAttemptFenced))
        {
            await foreach (var record in events.ReadAsync(owner.Stream, 0, ct).ConfigureAwait(false))
            {
                if (record.ResourceOffset >= owner.CommittedStreamPosition)
                    break;
                if (record.Event is ProgramCreationAttemptFenced fence && fence.ExpectedPosition != record.ResourceOffset)
                    throw new ImmutableContentIntegrityException("A creation fence differs from its exact physical source position.");
            }
        }
        var replay = new ComplianceProgram(owner.TenantId, owner.Id, owner.Acceptance.SelectedLogicalId);
        var logical = new HashSet<Uuid>();
        var known = NativeReplayCommitment.Empty;
        foreach (var fact in facts)
        {
            if (fact.Metadata.AggregateVersion <= owner.NativeCut.KnownThroughVersion)
                known = NativeReplayCommitment.Append(known, fact, true);
            if (fact is ProgramCreationAttemptFenced)
            {
                try
                {
                    replay.ObserveVerified(fact);
                }
                catch (InvalidOperationException error)
                {
                    throw new ImmutableContentIntegrityException("The program prefix contains an invalid creation fence: " + error.Message);
                }
                continue;
            }
            if (fact is not IProgramFact native || native.Operation is null || !logical.Add(native.Operation.LogicalId))
                throw new ImmutableContentIntegrityException("The program prefix contains another fact kind or repeated logical acceptance.");
            try
            {
                ValidateHeader(native);
                replay.ObserveVerified(fact);
            }
            catch (InvalidOperationException error)
            {
                throw new ImmutableContentIntegrityException("The program prefix contains an invalid native transition: " + error.Message);
            }
            if (native.Operation.LogicalId == owner.Acceptance.SelectedLogicalId &&
                (owner.Acceptance.SelectedFact is not { } selected || selected.GetType() != fact.GetType() ||
                    !selected.Equals(fact) || selected.Metadata != fact.Metadata))
                throw new ImmutableContentIntegrityException("The selected program acceptance differs from its actual payload and full metadata.");
        }
        if (replay.IsCreated != owner.IsCreated || replay.Revision != owner.Revision || replay.NativeSequence != owner.NativeSequence ||
            replay.CurrentContent != owner.CurrentContent || replay.CriteriaEditionId != owner.CriteriaEditionId ||
            replay.InitialCriteriaPublication != owner.InitialCriteriaPublication ||
            replay.CreationGeneration != owner.CreationGeneration ||
            replay.FencedCreationIntent != owner.FencedCreationIntent || replay.FencedCreationActor != owner.FencedCreationActor ||
            replay.Stage != owner.Stage ||
            replay.LastChangeWasSelection != owner.LastChangeWasSelection || !Same(replay.CurrentSelection, owner.CurrentSelection))
            throw new ImmutableContentIntegrityException("The verified program prefix differs from compact current authority.");
        owner.NativeCut.Confirm(owner, replay.NativeCut.Digest, replay.NativeCut.MetadataDigest, known);
        ct.ThrowIfCancellationRequested();
        return new ProgramHistorySnapshot(owner, facts);
    }

    public static void ValidateHeader(IProgramFact fact)
    {
        var owner = new ComplianceProgram(fact.TenantId, fact.ProgramId);
        var operation = fact.Operation;
        var kind = fact switch
        {
            ProgramCreated => nameof(CreateProgram),
            ProgramRenamed => nameof(RenameProgram),
            ProgramTargetsRevised => nameof(ReviseProgramTargets),
            ProgramStageChanged => nameof(ChangeProgramStage),
            ProgramRevised => nameof(ReviseProgram),
            ProgramCriteriaEditionSelected => nameof(SelectProgramCriteriaEdition),
            _ => throw new ImmutableContentIntegrityException("The program has another native fact kind."),
        };
        if (fact.TenantId == Uuid.Empty || fact.ProgramId == Uuid.Empty || fact.Revision < 1 || fact.NativeSequence < 1 ||
            fact.ChangeCount is < 0 or > 1 || fact.ChangeCount == 0 &&
                fact is not (ProgramCriteriaEditionSelected or ProgramRenamed or ProgramTargetsRevised) ||
            operation is null || operation.Actor is null || operation.Actor.Display is null || operation.Actor.Kind != "member" ||
            operation.AuthoredIntentSha256 is not { Length: 64 } ||
            !Uuid.TryParse(operation.Actor.Id, CultureInfo.InvariantCulture, out var member) || member == Uuid.Empty ||
            !NativeOwnerHistory.IsOwnRoot(owner, operation, kind, operation.OriginalExpectedRevision) ||
            (fact is ProgramCreated ? operation.LogicalId != owner.Id || operation.OriginalExpectedRevision is not null
                : operation.OriginalExpectedRevision is not { } expected || expected > long.MaxValue) ||
            !Reference(fact.Content, ProgramContent.Schema) || !Reference(fact.FirstResponse, FirstResponses.Schema) ||
            !Reference(fact.OperationResult, "mutation-result-content.v1"))
            throw new ImmutableContentIntegrityException("The program header differs from its exact native root, member or immutable references.");
        if (fact is ProgramCriteriaEditionSelected selection && operation.AuthoredIntentSha256 !=
            AuthoredIntentDigest.Compute(new SelectProgramCriteriaEdition(operation.LogicalId, fact.TenantId, fact.ProgramId,
                (long)operation.OriginalExpectedRevision!.Value, selection.EditionId)))
            throw new ImmutableContentIntegrityException("The program criteria selection differs from its exact authored command binding.");
        if (fact is ProgramCriteriaEditionSelected selected &&
            (selected.CriteriaPublication is null) != (selected.AccessAdmission is null))
            throw new ImmutableContentIntegrityException("The program criteria selection has partial admission evidence.");
        if (fact is ProgramCriteriaEditionSelected { CriteriaPublication: { } selectionProof } selectedWithProof &&
            (selectionProof.EditionId != selectedWithProof.EditionId ||
             selectionProof.EditionId == Uuid.Empty || selectionProof.EventId == Uuid.Empty ||
             !ProgramAdmissionEvidence.Matches(selectedWithProof.AccessAdmission, fact.TenantId,
                 operation.LogicalId, owner.Stream, operation)))
            throw new ImmutableContentIntegrityException("The program criteria selection has inconsistent publication evidence.");
        if (fact is ProgramCreated created && ((created.CriteriaEditionId is null) != (created.CriteriaPublication is null) ||
            (created.CriteriaPublication is null) != (created.AccessAdmission is null) ||
            created.CriteriaPublication is { } publication && (publication.EditionId == Uuid.Empty ||
                publication.EventId == Uuid.Empty || created.CriteriaEditionId != publication.EditionId ||
                !ProgramAdmissionEvidence.Matches(created.AccessAdmission, fact.TenantId,
                    owner.Id, owner.Stream, operation, created.CreationGeneration))))
            throw new ImmutableContentIntegrityException("The program creation has inconsistent publication evidence.");
        if (fact is ProgramRenamed renamed &&
            (string.IsNullOrWhiteSpace(renamed.PreviousName) || string.IsNullOrWhiteSpace(renamed.Name) ||
             renamed.Name != renamed.Name.Trim() || !Reference(renamed.PreviousContent, ProgramContent.Schema) ||
             renamed.ChangeCount != (renamed.Name == renamed.PreviousName ? 0 : 1) ||
             renamed.ChangeCount == 0 && renamed.Content != renamed.PreviousContent ||
             renamed.ChangeCount == 1 && renamed.Content == renamed.PreviousContent ||
             operation.AuthoredIntentSha256 != AuthoredIntentDigest.Compute(new RenameProgram(operation.LogicalId,
                 fact.TenantId, fact.ProgramId, (long)operation.OriginalExpectedRevision!.Value, renamed.Name))))
            throw new ImmutableContentIntegrityException("The program rename differs from its exact authored command binding.");
        if (fact is ProgramTargetsRevised targets &&
            (!Reference(targets.PreviousContent, ProgramContent.Schema) || targets.Plan is null ||
             targets.ChangeCount == 0 && targets.Content != targets.PreviousContent ||
             targets.ChangeCount == 1 && targets.Content == targets.PreviousContent ||
             operation.AuthoredIntentSha256 != AuthoredIntentDigest.Compute(new ReviseProgramTargets(operation.LogicalId,
                 fact.TenantId, fact.ProgramId, (long)operation.OriginalExpectedRevision!.Value, targets.Plan))))
            throw new ImmutableContentIntegrityException("The program target revision differs from its exact authored command binding.");
        if (fact is ProgramStageChanged stage &&
            (stage.PreviousStage is null || stage.Content is null || stage.Support is null ||
             ProgramRules.StageError(fact.TenantId, fact.ProgramId, stage.PreviousStage, stage.Stage,
                 stage.Support, stage.Rationale) is not null ||
             operation.AuthoredIntentSha256 != AuthoredIntentDigest.Compute(new ChangeProgramStage(operation.LogicalId,
                 fact.TenantId, fact.ProgramId, (long)operation.OriginalExpectedRevision!.Value, stage.Stage,
                 new NativeFactReference(stage.Support.Source.Source, stage.Support.Source.EventId,
                     stage.Support.Source.AggregateVersion), stage.Support.Source.ResourcePosition, stage.Rationale))))
            throw new ImmutableContentIntegrityException("The program stage transition differs from its exact authored command binding.");
    }

    static bool Reference(ImmutableContentRef? reference, string schema) => reference is not null &&
        reference.ContentId != Uuid.Empty && reference.Bytes > 0 && reference.Sha256 is { Length: 64 } &&
        reference.Sha256.All(Uri.IsHexDigit) && reference.Schema == schema && reference.MediaType == "application/json";

    static bool Same(DomainEvent? actual, DomainEvent? expected) => actual is null ? expected is null
        : expected is not null && actual.GetType() == expected.GetType() && actual.Equals(expected) && actual.Metadata == expected.Metadata;
}
