using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.MethodologyTemplates.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.MethodologyTemplates.Models;
using Badger.Features.MethodologyTemplates.Queries;
using Badger.Features.MethodologyTemplates.Readers;
namespace Badger.Features.MethodologyTemplates.Handlers;

public sealed class GetMethodologyTemplateVersionHandler(IMethodologyTemplateDirectoryReader directory,
    MethodologyTemplateDirectoryReadConsistency consistency, MethodologyTemplateReader templates)
    : IRequestHandler<GetMethodologyTemplateVersion, MethodologyTemplateVersionView>
{
    public async ValueTask<Result<MethodologyTemplateVersionView>> HandleAsync(
        IRequestContext<GetMethodologyTemplateVersion> context, CancellationToken ct)
    {
        var request = context.Request;
        var fence = await consistency.CaptureAsync(ct).ConfigureAwait(false);
        if (!fence.IsSuccess)
            return Result<MethodologyTemplateVersionView>.Failure(fence.Error!);
        try
        {
            var identity = await directory.FindVersionAsync(request.MethodologyTemplateVersionId, ct).ConfigureAwait(false);
            var version = identity is null || identity.SeparateDraftLine ? null : await templates.VersionAsync(identity.TemplateId,
                identity.VersionNumber, ct).ConfigureAwait(false);
            var confirmed = await consistency.ConfirmAsync(fence.Value, ct).ConfigureAwait(false);
            if (!confirmed.IsSuccess)
                return Result<MethodologyTemplateVersionView>.Failure(confirmed.Error!);
            if (identity is null || identity.SeparateDraftLine)
                return Result<MethodologyTemplateVersionView>.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The published methodology-template version was not found."));
            if (version is null || version.TemplateId != identity.TemplateId ||
                version.VersionId != request.MethodologyTemplateVersionId || version.Status != "published")
                return Result<MethodologyTemplateVersionView>.Failure(new RequestError(RequestErrorKind.Conflict,
                    "The publication identity differs from its native owner."));
            return Result<MethodologyTemplateVersionView>.Success(version);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result<MethodologyTemplateVersionView>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The methodology template's immutable content cannot be verified.",
                isTransient: exception is ImmutableContentUnavailableException));
        }
    }
}
