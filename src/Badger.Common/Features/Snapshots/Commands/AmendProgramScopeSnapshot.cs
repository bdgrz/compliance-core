using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;
using Badger.Features.Snapshots.Models;
namespace Badger.Features.Snapshots.Commands;

[Discriminator("bdgrz.snapshot.program_scope.amend", 1)]
public sealed record AmendProgramScopeSnapshot(Uuid TenantId, Uuid SnapshotId,
    Uuid ProgramId, long ExpectedProgramRevision, Uuid BoundaryId,
    Uuid ApprovedBoundaryVersionId, string Reason)
    : IRequest<SnapshotRegistration>, IProgramScopedRequest, IClientManagementMutationRequest, ICallable;
