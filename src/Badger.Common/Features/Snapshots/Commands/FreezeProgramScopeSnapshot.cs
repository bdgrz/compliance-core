using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;
using Badger.Features.Snapshots.Models;
namespace Badger.Features.Snapshots.Commands;

[Discriminator("bdgrz.snapshot.program_scope.freeze", 1)]
public sealed record FreezeProgramScopeSnapshot(Uuid TenantId, Uuid ProgramId,
    long ExpectedProgramRevision, Uuid BoundaryId, Uuid ApprovedBoundaryVersionId)
    : IRequest<SnapshotRegistration>, IProgramScopedRequest, IClientManagementMutationRequest, ICallable;
