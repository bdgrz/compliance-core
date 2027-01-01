using Cntryl.Portia;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Readers;
using Badger.Features.Evidence.Models;
namespace Badger.Features.Controls.Services;

public sealed class ControlDraftReadConsistency(IControlDraftDirectoryReader directory, ControlReader controls)
{
    public async ValueTask<Result<ControlDraftView>> GetAsync(Uuid tenantId, Uuid programId, Uuid controlId,
        long? minimumRevision, CancellationToken ct)
    {
        if (minimumRevision is < 1)
            return Result<ControlDraftView>.Failure(new RequestError(RequestErrorKind.Validation,
                "The minimum control draft revision must be positive."));
        try
        {
            var source = await controls.ReadAsync(tenantId, programId, controlId, ct).ConfigureAwait(false);
            if (!source.IsVisible || source.Draft is null)
                return Result<ControlDraftView>.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The control draft was not found."));
            var discovered = await directory.GetAsync(tenantId, controlId, ct).ConfigureAwait(false);
            if (discovered is not null && discovered.TenantId == tenantId && discovered.ProgramId == programId &&
                discovered.ControlId == controlId && discovered.Revision >= source.Revision &&
                (minimumRevision is null || source.Revision >= minimumRevision))
                return Result<ControlDraftView>.Success(source.Draft);
            return Result<ControlDraftView>.Failure(new RequestError(RequestErrorKind.Conflict,
                minimumRevision is { } minimum && source.Revision < minimum
                    ? $"The control draft source has not reached revision {minimum}."
                    : "The control draft projection has not reached the requested revision.", isTransient: true));
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result<ControlDraftView>.Failure(ControlReadFailure.Of(error));
        }
    }
}
