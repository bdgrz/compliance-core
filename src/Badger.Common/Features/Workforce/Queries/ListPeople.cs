using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Workforce.Contracts;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Queries;

[Discriminator("bdgrz.workforce.person.list", 1)]
public sealed record ListPeople(Uuid TenantId, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<PersonView>>, IWorkforceRequest, ICallable;
