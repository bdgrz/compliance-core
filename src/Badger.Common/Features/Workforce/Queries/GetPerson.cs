using Cntryl.Portia;
using Badger.Features.Workforce.Contracts;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Queries;

[Discriminator("bdgrz.workforce.person.get", 1)]
public sealed record GetPerson(Uuid TenantId, Uuid PersonId, long? MinimumRevision = null)
    : IReadOnlyRequest, IRequest<PersonView>, IWorkforceRequest, ICallable;
