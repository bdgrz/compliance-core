using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Commitments.Models;
using Badger.Features.Programs.Contracts;
using Badger.Features.Retention.Models;
namespace Badger.Features.Commitments.Queries;

[Discriminator("bdgrz.commitment.decision.list", 1)]
public sealed record ListCommitmentDecisions(Uuid TenantId, Uuid ProgramId, Uuid DraftId,
    int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<CommitmentDecisionView>>, IProgramScopedRequest, ICallable;
