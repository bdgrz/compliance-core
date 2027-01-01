using Cntryl.Portia;
using Badger.Features.Boundaries.Contracts;
namespace Badger.Features.Boundaries.Models;

public sealed record BoundaryDraftCreatedContent(Uuid TenantId, Uuid BoundaryId, Uuid ProgramId,
    Uuid DraftVersionId, BoundaryContent Content, Uuid AuthorMemberId,
    string AuthorDisplay, DateTimeOffset ChangedAt) : IBoundaryMutationContent;
