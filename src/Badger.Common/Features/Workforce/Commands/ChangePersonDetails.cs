using Badger.Features.AccessControl.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Workforce.Contracts;
using Badger.Features.Workforce.Models;
using Cntryl.Portia;

namespace Badger.Features.Workforce.Commands;

[Discriminator("bdgrz.workforce.person.details.change", 1)]
public sealed record ChangePersonDetails(Uuid CommandId, Uuid TenantId, Uuid PersonId, long ExpectedRevision,
    string DisplayName, string? WorkEmail = null, PersonalContactDetails? PersonalContact = null)
    : IRequest<UnitResult>, IIdentifiedRequest, IWorkforceRequest, IClientManagementMutationRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
