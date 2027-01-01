using Cntryl.Portia;
using Badger.Features.Boundaries.Contracts;
namespace Badger.Features.Boundaries.Models;

public sealed record BoundarySuccessorProposedContent(Uuid TenantId, Uuid BoundaryId,
    Uuid DraftVersionId, Uuid PredecessorVersionId, BoundaryContent Content,
    Uuid AuthorMemberId, string AuthorDisplay, DateTimeOffset ChangedAt) : IBoundaryMutationContent;
