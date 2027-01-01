using System.Globalization;
using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Projections;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Controls.Services;

/// <summary>
///     Serves approved-version and decision reads from verified native source/content at an exact owner cut.
///     Discovery and presentation histories never become command-owner state.
/// </summary>
public sealed class ControlActivationSource(ControlReader controls)
{
    public const int MaximumPageSize = 200;

    public async ValueTask<Result<ControlReadSnapshot>> LoadAsync(Uuid tenantId, Uuid programId,
        Uuid controlId, CancellationToken ct)
    {
        try
        {
            var control = await controls.ReadAsync(tenantId, programId, controlId, ct).ConfigureAwait(false);
            return control.IsVisible ? Result<ControlReadSnapshot>.Success(control)
                : Result<ControlReadSnapshot>.Failure(new RequestError(RequestErrorKind.NotFound, "The control was not found."));
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result<ControlReadSnapshot>.Failure(ControlReadFailure.Of(error));
        }
    }

    public static Result<ControlVersionView> Version(ControlVersionView? version, string missing) =>
        version is not null
            ? Result<ControlVersionView>.Success(version)
            : Result<ControlVersionView>.Failure(new RequestError(RequestErrorKind.NotFound,
                missing));

    public static Result<Page<T>> Paginate<T>(IReadOnlyList<T> items, int? limit, string? cursor,
        string record)
    {
        if (limit is < 1 or > MaximumPageSize)
            return Result<Page<T>>.Failure(new RequestError(RequestErrorKind.Validation,
                $"The {record} list limit must be between 1 and {MaximumPageSize}."));
        var offset = 0;
        if (cursor is not null && (!int.TryParse(cursor, NumberStyles.None,
                CultureInfo.InvariantCulture, out offset) || offset < 1 || offset > items.Count))
            return Result<Page<T>>.Failure(new RequestError(RequestErrorKind.Validation,
                $"The {record} cursor is invalid."));
        var take = limit ?? 50;
        var page = items.Skip(offset).Take(take).ToArray();
        var next = offset + page.Length;
        return Result<Page<T>>.Success(new Page<T>([.. page],
            next < items.Count ? next.ToString(CultureInfo.InvariantCulture) : null));
    }
}
