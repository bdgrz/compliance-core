using Cntryl.Portia;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Controls.Services;
using Badger.Features.NamedRecords.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Queries;
namespace Badger.Features.Controls.Handlers;

public sealed class GetEffectiveControlVersionHandler(ControlActivationSource source)
    : IRequestHandler<GetEffectiveControlVersion, ControlVersionView>
{
    public async ValueTask<Result<ControlVersionView>> HandleAsync(
        IRequestContext<GetEffectiveControlVersion> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.EffectiveOn == default)
            return Result<ControlVersionView>.Failure(new RequestError(
                RequestErrorKind.Validation, "An effective date is required."));
        var control = await source.LoadAsync(request.TenantId, request.ProgramId,
            request.ControlId, ct).ConfigureAwait(false);
        return control.IsSuccess
            ? ControlActivationSource.Version(control.Value.EffectiveVersion(request.EffectiveOn),
                "No approved control version is effective on that date.")
            : Result<ControlVersionView>.Failure(control.Error);
    }
}
