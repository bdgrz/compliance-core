using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.SystemDescription.Services;
using Badger.Features.Tenants.Processes;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Models;
using Badger.Features.SystemDescription.Queries;
using Badger.Features.SystemDescription.Readers;
namespace Badger.Features.SystemDescription.Handlers;

public sealed class GetSystemDescriptionHandler(SystemDescriptionReader descriptions, SystemDescriptionReadConsistency consistency)
    : IRequestHandler<GetSystemDescription, SystemDescriptionView>
{
    public async ValueTask<Result<SystemDescriptionView>> HandleAsync(IRequestContext<GetSystemDescription> context, CancellationToken ct)
    {
        var r = context.Request;
        try
        {
            var read = await descriptions.ReadAsync(r.TenantId, r.ProgramId, r.SystemDescriptionId, ct).ConfigureAwait(false);
            if (read.CurrentVersion is null)
                return Result<SystemDescriptionView>.Failure(new RequestError(RequestErrorKind.NotFound, "The system description was not found."));
            var confirmed = await consistency.ConfirmAsync(read, ct).ConfigureAwait(false);
            return confirmed.IsSuccess ? Result<SystemDescriptionView>.Success(read.View) : Result<SystemDescriptionView>.Failure(confirmed.Error!);
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result<SystemDescriptionView>.Failure(SystemDescriptionReadFailure.Of(failure));
        }
    }
}
