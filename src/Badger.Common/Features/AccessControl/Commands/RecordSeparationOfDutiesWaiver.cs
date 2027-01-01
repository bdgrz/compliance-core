using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Commands;

[Discriminator("bdgrz.sod-waiver.record", 1)]
public sealed record RecordSeparationOfDutiesWaiver(
    Uuid TenantId,
    SeparationOfDutiesWaiverScope Scope,
    Uuid BeneficiaryUserId,
    string Rationale,
    DateTimeOffset ExpiresAt)
    : IRequest<PortiaCreateOutcome<SeparationOfDutiesWaiverView>>, ISeparationOfDutiesWaiverAdminRequest, IClientManagementMutationRequest, ICallable;
