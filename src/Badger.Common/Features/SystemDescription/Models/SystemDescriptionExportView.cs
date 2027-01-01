using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.SystemDescription.Models;

/// <summary>A report-ready export identity tied to one approved description version.</summary>
public sealed record SystemDescriptionExportView(Uuid ExportId, Uuid VersionId, long Version,
    string Format, string ExportKey, string ContentSha256, Uuid GeneratedByMemberId,
    string GeneratedByDisplay, DateTimeOffset GeneratedAt);
