using Cntryl.Portia;
using Badger.Features.Boundaries.Contracts;
namespace Badger.Features.Boundaries.Models;

public sealed record BoundaryDraftRevisedContent(Uuid TenantId, Uuid BoundaryId,
    Uuid DraftVersionId, long Revision, BoundaryContent Content, Uuid AuthorMemberId,
    string AuthorDisplay, DateTimeOffset ChangedAt) : IBoundaryMutationContent;
