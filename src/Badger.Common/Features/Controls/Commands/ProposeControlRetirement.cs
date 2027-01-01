using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Controls.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Controls.Commands;

[Discriminator("bdgrz.control.retirement.propose", 2)]
public sealed record ProposeControlRetirement(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    Uuid ExpectedApprovedVersionId, DateOnly EffectiveUntil, string Rationale)
    : IRequest<ControlRetirementRegistration>, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
