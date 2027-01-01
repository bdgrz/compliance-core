using Cntryl.Portia;
using Badger.Features.Workforce.Contracts;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Commands;

/// <summary>Records a workforce person manually. A person need not be a platform member.</summary>
[Discriminator("bdgrz.workforce.person.record", 2)]
public sealed record RecordPerson(Uuid PersonId, Uuid TenantId, string DisplayName, string? WorkEmail = null,
    PersonalContactDetails? PersonalContact = null)
    : IRequest<PersonRegistration>, IIdentifiedRequest, IWorkforceRequest, IClientManagementMutationRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => PersonId;
}
