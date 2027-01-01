using Badger.Features.NativeOperations.Models;
using Badger.Features.Workforce.Commands;
using Badger.Features.Workforce.Services;
using Cntryl.Portia;

namespace Badger.Features.Workforce.Handlers;

public sealed class UnlinkPersonFromMemberHandler(PersonMemberLinks links) : IRequestHandler<UnlinkPersonFromMember, UnitResult>
{
    public ValueTask<Result<UnitResult>> HandleAsync(IRequestContext<UnlinkPersonFromMember> context, CancellationToken ct) =>
        links.UnlinkAsync(context, ct);
}
