using Badger.Execution.Persistence;
using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Risks.Contracts;
using Badger.Features.Risks.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Proofs.Models;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Events;
using Badger.Features.Risks.Models;
namespace Badger.Features.Risks.Services;

public static class RiskDraftFactContent
{
    public const string Schema = "risk-draft-revision-content.v1";
    public static RiskDraftAuthorityHeader Header(RiskDraftRevisionView value) => new(value.TenantId, value.ProgramId,
        value.RiskId, value.Identifier, value.Revision, value.ChangedByMemberId, value.ChangedByDisplay, value.Actor, value.ChangedAt);
    public static async ValueTask<RiskDraftRevisionView> ReadAsync(IImmutableContentStore content, IRiskDraftFact fact, CancellationToken ct = default)
    {
        ValidateNative((DomainEvent)fact);
        var header = fact.Header;
        var value = await content.ReadJsonAsync<RiskDraftRevisionView>(header.TenantId.ToString(), fact.Content, ct).ConfigureAwait(false);
        if (value is null || Header(value) != header || RiskDraftRules.Validate(value.Identifier, value.Content) is not null ||
            ContentDigest.OfJson(value.Content) != ContentDigest.OfJson(RiskDraftRules.Clean(value.Content)))
            throw new ImmutableContentIntegrityException("The risk draft immutable narrative differs from its native authority.");
        return value;
    }
    public static void ValidateNative(DomainEvent value)
    {
        if (value is not IRiskDraftFact fact || fact.Header is not { } header || fact.Operation is not { } operation ||
            !Reference(fact.Content, Schema) || header.TenantId == Uuid.Empty || header.ProgramId == Uuid.Empty ||
            header.RiskId == Uuid.Empty || header.Revision < 1 || fact.NativeSequence != header.Revision ||
            RiskDraftRules.ValidateIdentifier(header.Identifier) is not null ||
            header.RiskId != RiskDraft.IdFor(header.TenantId, header.ProgramId, header.Identifier) ||
            header.ActorMemberId == Uuid.Empty || string.IsNullOrWhiteSpace(header.ActorDisplay) || header.Actor is null ||
            operation.Actor is null || operation.Actor != header.Actor || operation.AcceptedAt != header.ChangedAt ||
            operation.LogicalId == Uuid.Empty || operation.RootOperationId != operation.LogicalId || operation.Episode != header.RiskId.ToString() ||
            operation.AuthoredIntentSha256 is not { Length: 64 } || !operation.AuthoredIntentSha256.All(Uri.IsHexDigit) ||
            operation.Owner != new EventStreamAddress(header.TenantId.ToString(), RiskDraft.Area, header.RiskId.ToString()) ||
            operation.FirstOwner != operation.Owner || operation.AffectedOwner != operation.Owner || operation.ExpectedRevisionOwner != operation.Owner ||
            !Reference(fact.FirstResponse, FirstResponses.Schema) || !Reference(fact.OperationResult, "mutation-result-content.v1") ||
            value is RiskDraftCreated && (header.Revision != 1 || operation.LogicalId != header.RiskId || operation.CommandKind != nameof(CreateRiskDraft) ||
                operation.OriginalExpectedRevision is not null) ||
            value is RiskDraftRevised && (header.Revision < 2 || operation.CommandKind != nameof(ReviseRiskDraft) ||
                operation.OriginalExpectedRevision != unchecked((ulong)(header.Revision - 1))) ||
            value is not RiskDraftCreated and not RiskDraftRevised || DomainEventPayload.Size(value) > DomainEventPayload.MaximumBytes)
            throw new ImmutableContentIntegrityException("The risk draft native source has another exact owner, actor, intent, gate or schema.");
    }
    public static DomainEventMetadata Metadata(DomainEvent value)
    {
        DomainEventMetadata metadata;
        try
        { metadata = value.Metadata; }
        catch (InvalidOperationException) { throw new ImmutableContentIntegrityException("The risk draft native source carries no committed metadata."); }
        if (value is not IRiskDraftFact fact || metadata.IsAudit || metadata.EventId == Uuid.Empty ||
            metadata.AggregateId != fact.Header.RiskId || metadata.AggregateVersion == 0 || metadata.OccurredOn == default)
            throw new ImmutableContentIntegrityException("The risk draft native source metadata has another exact aggregate binding.");
        return metadata;
    }
    static bool Reference(ImmutableContentRef? value, string schema) => value is not null && value.ContentId != Uuid.Empty && value.Bytes >= 0 &&
        value.Schema == schema && value.MediaType == ImmutableContentStoreExtensions.JsonMediaType && value.Sha256 is { Length: 64 } && value.Sha256.All(Uri.IsHexDigit);
    public static RiskDraftView View(RiskDraftRevisionView revision) => new(revision.TenantId, revision.ProgramId,
        revision.RiskId, revision.Identifier, revision.Revision, "draft_unassessed", "unresolved", revision.Content,
        revision.ChangedByMemberId, revision.ChangedByDisplay, revision.ChangedAt)
    { LastChangedBy = revision.Actor };
}
