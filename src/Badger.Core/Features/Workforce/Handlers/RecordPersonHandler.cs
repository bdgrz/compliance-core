using Cntryl.Portia;
using Badger.Features.Workforce.Services;
using Badger.Features.Workforce.Commands;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Handlers;

public sealed class RecordPersonHandler(PersonOperations operations) : IRequestHandler<RecordPerson, PersonRegistration>
{
    public ValueTask<Result<PersonRegistration>> HandleAsync(IRequestContext<RecordPerson> context, CancellationToken ct) =>
        operations.RecordAsync(context, ct);
}
