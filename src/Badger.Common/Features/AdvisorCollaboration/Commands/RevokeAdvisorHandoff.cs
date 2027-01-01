using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AdvisorCollaboration.Commands;

/// <summary>Revokes an open handoff at the expected handoff revision; feedback admitted earlier is never discarded.</summary>
[Discriminator("bdgrz.advisor-collaboration.revoke-advisor-handoff", 2)]
public sealed record RevokeAdvisorHandoff(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid HandoffId,
    string Rationale, long ExpectedRevision)
    : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
