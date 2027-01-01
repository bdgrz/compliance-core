using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.MethodologyTemplates.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.MethodologyTemplates.Models;
using Badger.Features.MethodologyTemplates.Queries;
using Badger.Features.MethodologyTemplates.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.MethodologyTemplates.Handlers;

public sealed class ListMethodologyTemplatesHandler(IMethodologyTemplateDirectoryReader directory,
    MethodologyTemplateDirectoryReadConsistency consistency, MethodologyTemplateReader templates)
    : IRequestHandler<ListMethodologyTemplates, Page<MethodologyTemplateSummaryView>>
{
    public async ValueTask<Result<Page<MethodologyTemplateSummaryView>>> HandleAsync(
        IRequestContext<ListMethodologyTemplates> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.Limit is < 1 or > 200 || !MethodologyTemplateCatalogCursor.TryUnwrap(request.TenantId,
            request.ProgramId, request.Cursor, out var cursor))
            return Result<Page<MethodologyTemplateSummaryView>>.Failure(new RequestError(RequestErrorKind.Validation,
                "The methodology page limit or scoped cursor is invalid."));
        var fence = await consistency.CaptureAsync(ct).ConfigureAwait(false);
        if (!fence.IsSuccess)
            return Result<Page<MethodologyTemplateSummaryView>>.Failure(fence.Error!);
        try
        {
            var identities = await directory.ListAsync(request.Limit ?? 50, cursor, ct).ConfigureAwait(false);
            var summaries = new List<MethodologyTemplateSummaryView>(identities.Items.Length);
            foreach (var identity in identities.Items.Where(identity => !identity.SeparateDraftLine))
            {
                var current = await templates.PublicationAsync(identity.TemplateId, ct).ConfigureAwait(false);
                var published = current.Version;
                if (published is null)
                    return Result<Page<MethodologyTemplateSummaryView>>.Failure(new RequestError(RequestErrorKind.Conflict,
                        "A listed publication differs from its native owner."));
                summaries.Add(new MethodologyTemplateSummaryView(request.TenantId, request.ProgramId, identity.TemplateId,
                    published.Content.Name, current.Owner.IsRetired ? "retired" : "active",
                    current.Owner.IsRetired ? current.Owner.UpdatedAt : published.ApprovedAt!.Value));
            }
            var confirmed = await consistency.ConfirmAsync(fence.Value, ct).ConfigureAwait(false);
            return confirmed.IsSuccess
                ? Result<Page<MethodologyTemplateSummaryView>>.Success(new Page<MethodologyTemplateSummaryView>([.. summaries],
                    MethodologyTemplateCatalogCursor.Wrap(request.TenantId, request.ProgramId, identities.NextCursor)))
                : Result<Page<MethodologyTemplateSummaryView>>.Failure(confirmed.Error!);
        }
        catch (MethodologyTemplateDirectoryQueryException)
        {
            return Result<Page<MethodologyTemplateSummaryView>>.Failure(new RequestError(RequestErrorKind.Validation,
                "The methodology page cursor is invalid."));
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result<Page<MethodologyTemplateSummaryView>>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The methodology template's immutable content cannot be verified.",
                isTransient: exception is ImmutableContentUnavailableException));
        }
    }
}
