using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Workforce.Services;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Workforce.Models;
using Badger.Features.Workforce.Queries;
using Badger.Features.Workforce.Readers;
namespace Badger.Features.Workforce.Handlers;

public sealed class ListPeopleHandler(IPersonDirectoryReader directory,
    PersonReadConsistency consistency) : IRequestHandler<ListPeople, Page<PersonView>>
{
    public async ValueTask<Result<Page<PersonView>>> HandleAsync(
        IRequestContext<ListPeople> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.Limit is < 1 or > 200)
            return Result<Page<PersonView>>.Failure(new RequestError(RequestErrorKind.Validation,
                "The person list limit must be between 1 and 200."));
        var ready = await consistency.CaptureListFenceAsync(request.TenantId, ct)
            .ConfigureAwait(false);
        if (!ready.IsSuccess)
            return Result<Page<PersonView>>.Failure(ready.Error);
        Page<PersonView> page;
        try
        {
            page = await directory.ListAsync(request.TenantId, request.Limit ?? 50,
                request.Cursor, ct).ConfigureAwait(false);
        }
        catch (WorkforceDirectoryQueryException)
        {
            return Result<Page<PersonView>>.Failure(new RequestError(RequestErrorKind.Validation,
                "The person cursor is invalid."));
        }
        if (page.Items.Any(item => item.TenantId != request.TenantId))
            return Result<Page<PersonView>>.Failure(new RequestError(RequestErrorKind.NotFound, "The people were not found."));
        var verified = new List<PersonView>();
        foreach (var item in page.Items)
        {
            var source = await consistency.GetAsync(request.TenantId, item.PersonId, item.Revision, ct).ConfigureAwait(false);
            if (!source.IsSuccess)
                return Result<Page<PersonView>>.Failure(source.Error!);
            verified.Add(source.Value with { PersonalContact = null, RestrictedFieldsRedacted = true });
        }
        var held = await consistency.EnsureFenceHeldAsync(request.TenantId, ready.Value, ct).ConfigureAwait(false);
        return held.IsSuccess
            ? Result<Page<PersonView>>.Success(new Page<PersonView>([.. verified], page.NextCursor))
            : Result<Page<PersonView>>.Failure(held.Error!);
    }
}
