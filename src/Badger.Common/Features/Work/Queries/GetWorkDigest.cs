using Cntryl.Portia;
using Badger.Features.Programs.Contracts;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Models;
namespace Badger.Features.Work.Queries;

/// <summary>The acting member's weekly digest: their overdue items and items due in the next 7 days.</summary>
[Discriminator("bdgrz.work.digest.get", 1)]
public sealed record GetWorkDigest(Uuid TenantId, Uuid ProgramId)
    : IReadOnlyRequest, IRequest<WorkDigestView>, IProgramReadRequest, ICallable;
