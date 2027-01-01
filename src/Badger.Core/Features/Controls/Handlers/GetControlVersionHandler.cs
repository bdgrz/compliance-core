using Cntryl.Portia;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Controls.Services;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Queries;
namespace Badger.Features.Controls.Handlers;

public sealed class GetControlVersionHandler(ControlActivationSource source)
    : IRequestHandler<GetControlVersion, ControlVersionView>
{
    public async ValueTask<Result<ControlVersionView>> HandleAsync(
        IRequestContext<GetControlVersion> context, CancellationToken ct)
    {
        var request = context.Request;
        var control = await source.LoadAsync(request.TenantId, request.ProgramId,
            request.ControlId, ct).ConfigureAwait(false);
        return control.IsSuccess
            ? ControlActivationSource.Version(control.Value.ReadVersions()
                    .SingleOrDefault(version => version.VersionId == request.VersionId),
                "The approved control version was not found.")
            : Result<ControlVersionView>.Failure(control.Error);
    }
}
