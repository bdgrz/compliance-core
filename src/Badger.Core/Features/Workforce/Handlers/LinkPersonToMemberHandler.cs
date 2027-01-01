using Badger.Features.NativeOperations.Models;
using Badger.Features.Workforce.Commands;
using Badger.Features.Workforce.Services;
using Cntryl.Portia;

namespace Badger.Features.Workforce.Handlers;

public sealed class LinkPersonToMemberHandler(PersonMemberLinks links) : IRequestHandler<LinkPersonToMember, UnitResult>
{
    public ValueTask<Result<UnitResult>> HandleAsync(IRequestContext<LinkPersonToMember> context, CancellationToken ct) =>
        links.LinkAsync(context, ct);
}
