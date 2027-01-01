using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Controls.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Controls.Readers;
using Badger.Features.Operations.Queries;
using Badger.Features.Operations.Readers;
namespace Badger.Features.Operations.Handlers;

/// <summary>Reads one occurrence with every attestation version and review decision.</summary>
public sealed class GetControlOccurrenceHandler(ControlReader controlSources, ControlOperationsReader operations,
    TimeProvider clock)
    : IRequestHandler<GetControlOccurrence, ControlOccurrenceView>
{
    public ValueTask<Result<ControlOccurrenceView>> HandleAsync(
        IRequestContext<GetControlOccurrence> context, CancellationToken ct) =>
        ControlSourceFailures.ClassifyAsync(() => HandleCoreAsync(context, ct));

    async ValueTask<Result<ControlOccurrenceView>> HandleCoreAsync(
        IRequestContext<GetControlOccurrence> context, CancellationToken ct)
    {
        var request = context.Request;
        var control = await ControlOperationsSource.LoadControlAsync(controlSources, request.TenantId,
            request.ProgramId, request.ControlId, ct).ConfigureAwait(false);
        if (control is null)
            return Result<ControlOccurrenceView>.Failure(ControlOperationsSource.ControlNotFound());
        var snapshot = await operations.ReadOccurrenceAsync(request.TenantId, request.ProgramId, request.ControlId,
            request.OccurrenceId, ct).ConfigureAwait(false);
        return snapshot.ReadOccurrence(request.ControlId, request.OccurrenceId,
                OperatingAuthority.VersionWindows(control), ControlOperationsSource.Today(clock)) is
        { } view
            ? Result<ControlOccurrenceView>.Success(view)
            : Result<ControlOccurrenceView>.Failure(ControlOperationsSource.OccurrenceNotFound());
    }
}
