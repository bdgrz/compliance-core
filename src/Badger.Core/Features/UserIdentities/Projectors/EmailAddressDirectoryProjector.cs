using Cntryl.Portia;
using Badger.Features.UserIdentities.Events;
using Badger.Features.UserIdentities.Projections;
using Badger.Features.Work.Authorizers;
namespace Badger.Features.UserIdentities.Projectors;

public sealed partial class EmailAddressDirectoryProjector(IEmailAddressDirectoryProjection projection)
    : IProjector,
      IProjectorHandler<EmailAddressReserved>,
      IProjectorHandler<EmailAddressVerified>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<EmailAddressReserved> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<EmailAddressVerified> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
