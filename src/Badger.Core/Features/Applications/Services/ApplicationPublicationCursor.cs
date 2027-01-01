using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
namespace Badger.Features.Applications.Services;

/// <summary>
///     Carries the exclusive global watermark of a publication cut inside a list cursor, so every later page of one
///     logical read observes the same frontier as the first. The inner cursor keeps its own format and validation.
/// </summary>
static class ApplicationPublicationCursor
{
    const string Prefix = "publication_cut_v1:";

    /// <summary>Wraps the next page's inner cursor with the watermark; no further page needs no cursor.</summary>
    public static string? Wrap(ulong watermark, string? inner) => inner is null
        ? null
        : $"{Prefix}{watermark.ToString(CultureInfo.InvariantCulture)}:{inner}";

    /// <summary>Splits a request cursor into its watermark (absent on the first page) and the inner cursor.</summary>
    public static Result<(ulong? Watermark, string? Inner)> Unwrap(string? cursor)
    {
        if (cursor is null || !cursor.StartsWith(Prefix, StringComparison.Ordinal))
            return Result<(ulong?, string?)>.Success((null, cursor));
        var rest = cursor[Prefix.Length..];
        var separator = rest.IndexOf(':', StringComparison.Ordinal);
        return separator > 0 && separator < rest.Length - 1 &&
               ulong.TryParse(rest[..separator], NumberStyles.None, CultureInfo.InvariantCulture, out var watermark)
            ? Result<(ulong?, string?)>.Success((watermark, rest[(separator + 1)..]))
            : Result<(ulong?, string?)>.Failure(new RequestError(RequestErrorKind.Validation,
                "The publication cursor is invalid."));
    }
}
