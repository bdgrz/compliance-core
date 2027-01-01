using Cntryl.Portia;
using Badger.Features.Workforce.Contracts;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Commands;

[Discriminator("bdgrz.workforce.person.revise", 2)]
public sealed record RevisePerson(Uuid CommandId, Uuid TenantId, Uuid PersonId, long ExpectedRevision,
    string DisplayName, string? WorkEmail = null, PersonalContactDetails? PersonalContact = null)
    : IRequest<UnitResult>, IIdentifiedRequest, IWorkforceRequest, IClientManagementMutationRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
