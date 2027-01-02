using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Persistence;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Risks.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Proofs.Models;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Events;
namespace Badger.Features.Risks.Services;

/// <summary>Validates one native source envelope without trusting its read or projection caller.</summary>
static class RiskEvaluationNativeFact
{
    /// <summary>True when the fact recorded an earlier requested decision instead of accepting its own command.</summary>
    public static bool Completes(IRiskEvaluationFact fact) => fact.Operation.LogicalId != fact.Operation.RootOperationId;

    public static IRiskEvaluationFact Require(DomainEvent value, bool committed = false)
    {
        if (value is not IRiskEvaluationFact fact || fact.Header is not { } header || fact.Operation is not { } op ||
            fact.TenantId == Uuid.Empty || fact.ProgramId == Uuid.Empty || fact.RiskId == Uuid.Empty || fact.Revision < 1 || fact.NativeSequence < 1 ||
            header.TenantId != fact.TenantId || header.ProgramId != fact.ProgramId || header.RiskId != fact.RiskId || header.Revision != fact.Revision ||
            header.AssessmentCount < 0 || header.AcceptanceCount < 0 || !Digest(header.ViewSha256))
            throw Invalid();
        var kind = value switch
        {
            RiskAssessmentRecorded => nameof(RecordRiskAssessment),
            RiskTreatmentChosen => nameof(ChooseRiskTreatment),
            RiskAccepted => nameof(AcceptRisk),
            _ => string.Empty,
        };
        var completes = Completes(fact);
        if (completes && value is not RiskTreatmentChosen)
            kind = nameof(CompleteRiskDecision);
        var schema = value is RiskAssessmentRecorded ? RiskEvaluationContent.AssessmentSchema :
            value is RiskTreatmentChosen ? RiskEvaluationContent.TreatmentSchema : RiskEvaluationContent.AcceptanceSchema;
        var stream = new EventStreamAddress(fact.TenantId.ToString(), RiskEvaluation.Area, fact.RiskId.ToString());
        if (kind.Length == 0 || !Reference(fact.ChangeContent, schema) || !Reference(fact.CurrentAuthorityContent, RiskEvaluationContent.AuthoritySchema) ||
            (completes ? fact.FirstResponse is not null : !Reference(fact.FirstResponse, FirstResponses.Schema)) || !Reference(fact.OperationResult, "mutation-result-content.v1") ||
            op.LogicalId == Uuid.Empty || op.RootOperationId == Uuid.Empty || completes == op.CausationEventId is null || op.CommandKind != kind ||
            op.Owner != stream || op.FirstOwner != stream || op.AffectedOwner != stream || op.ExpectedRevisionOwner != stream ||
            op.Episode != fact.RiskId.ToString() || op.OriginalExpectedRevision != unchecked((ulong)(fact.Revision - 1)) ||
            op.Actor is not { Kind: "member" } actor || !Uuid.TryParse(actor.Id, out var member) || member == Uuid.Empty ||
            op.AcceptedAt == default || !Digest(op.AuthoredIntentSha256))
            throw Invalid();
        if (committed)
        {
            var metadata = Metadata(value);
            if (metadata.IsAudit || metadata.EventId == Uuid.Empty || metadata.AggregateId != fact.RiskId ||
                metadata.AggregateVersion == 0 || metadata.OccurredOn == default)
                throw Invalid();
        }
        return fact;
    }

    public static DomainEventMetadata Metadata(DomainEvent value)
    {
        try
        { return value.Metadata; }
        catch (InvalidOperationException)
        {
            throw new ImmutableContentIntegrityException("The evaluation source carries no committed event metadata.");
        }
    }

    public static bool SameSource(DomainEvent candidate, DomainEvent stored)
    {
        var left = Require(candidate, true);
        var right = Require(stored, true);
        return candidate.GetType() == stored.GetType() && left.TenantId == right.TenantId && left.ProgramId == right.ProgramId &&
            left.RiskId == right.RiskId && left.Revision == right.Revision && left.NativeSequence == right.NativeSequence &&
            left.Header == right.Header && left.ChangeContent == right.ChangeContent && left.CurrentAuthorityContent == right.CurrentAuthorityContent &&
            left.Operation == right.Operation && left.FirstResponse == right.FirstResponse && left.OperationResult == right.OperationResult &&
            candidate.Metadata == stored.Metadata;
    }

    static bool Reference(ImmutableContentRef? value, string schema) => value is not null && value.ContentId != Uuid.Empty && value.Bytes >= 0 &&
        value.Schema == schema && value.MediaType == ImmutableContentStoreExtensions.JsonMediaType && Digest(value.Sha256);
    static bool Digest(string? value) => value is { Length: 64 } && value.All(Uri.IsHexDigit);
    static ImmutableContentIntegrityException Invalid() => new("The evaluation source has another exact native owner, metadata, actor, intent or result binding.");
}
