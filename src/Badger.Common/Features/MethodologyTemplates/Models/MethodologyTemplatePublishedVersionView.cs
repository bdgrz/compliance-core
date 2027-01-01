using Cntryl.Portia;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;

namespace Badger.Features.MethodologyTemplates.Models;

/// <summary>Actual immutable published entries and recorded separate-draft approval, with their exact native source.</summary>
public sealed record MethodologyTemplatePublishedVersionView(Uuid TemplateId, Uuid VersionId, long Version,
    Uuid DraftId, long DraftRevision, Uuid ApprovalEventId, Uuid ApprovedBy, DateTimeOffset PublishedAt,
    ImmutableContentRef EntriesContent, IReadOnlyList<MethodologyTemplateRecordContent> Entries,
    IReadOnlyList<string> ChangedEntryKeys, NativeFactReference PublicationSource, ulong PublicationPosition);
