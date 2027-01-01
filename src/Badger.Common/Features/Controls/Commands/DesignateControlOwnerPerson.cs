using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Controls.Commands;

/// <summary>
///     Designates a governed workforce person, who need not sign in, as owner of the exact
///     pending draft revision; a null <c>PersonId</c> clears the designation. Activation verifies
///     the person against the workforce roster.
/// </summary>
[Discriminator("bdgrz.control.owner_person.designate", 2)]
public sealed record DesignateControlOwnerPerson(Uuid CommandId, Uuid TenantId, Uuid ProgramId,
    Uuid ControlId, long ExpectedRevision, Uuid? PersonId, string Rationale)
    : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
