using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Commitments.Commands;

/// <summary>Records the retire commitment intent required by the owning feature workflow.</summary>
[Discriminator("bdgrz.commitments.retire-commitment", 2)]
public sealed record RetireCommitment(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid CommitmentId, long ExpectedRevision, DateOnly EffectiveOn, string Rationale) : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
