using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Commands;
namespace Badger.Features.AccessControl.Handlers;

public sealed class CompleteMemberRetirementHandler(MemberAuthorityCleanup cleanup)
    : IRequestHandler<CompleteMemberRetirement>
{
    public ValueTask<Result> HandleAsync(IRequestContext<CompleteMemberRetirement> context,
        CancellationToken ct) => cleanup.CompleteAsync(context, ct);
}
