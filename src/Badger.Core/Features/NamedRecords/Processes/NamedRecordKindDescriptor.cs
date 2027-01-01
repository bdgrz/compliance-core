using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.NamedRecords.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.TechnologyInventory.Aggregates;
namespace Badger.Features.NamedRecords.Processes;

/// <summary>
///     Everything the shared admission, receivers and process runner need to know about one named record family: its
///     owners, how a content document names a claim, and the wire vocabulary of its commands and schemas. The three
///     families (provider, location, operational process) differ only in these values.
/// </summary>
public sealed record NamedRecordKindDescriptor(
    NamedRecordKind Kind,
    string Noun,
    string ClaimOwnerType,
    string ClaimArea,
    string CreateCommandKind,
    string ReviseCommandKind,
    string ClaimCommandKind,
    string ApplyCommandKind,
    string ReleaseCommandKind,
    string CancelCommandKind,
    string AuthoredContentSchema,
    string CreatedContentSchema,
    string RevisedContentSchema,
    string ProcessName,
    Func<Uuid, Uuid, Uuid, NamedRecord> OpenRecord,
    Func<Uuid, EventStreamAddress, Uuid, NameClaim> OpenClaim,
    Func<ReadOnlyMemory<byte>, NamedContentName> ReadName,
    Func<bool, Uuid, long, (string Schema, byte[] Bytes)> ResultContent)
{
    /// <summary>The claim stream of a normalized name; the name kind only takes part for locations.</summary>
    public EventStreamAddress ClaimStream(Uuid tenantId, string? nameKind, string normalizedName)
    {
        ArgumentException.ThrowIfNullOrEmpty(normalizedName);
        var identity = Kind == NamedRecordKind.Location
            ? AggregateIdentity.Create(ClaimOwnerType, tenantId, nameKind ?? string.Empty, normalizedName)
            : AggregateIdentity.Create(ClaimOwnerType, tenantId, normalizedName);
        return new EventStreamAddress(tenantId.ToString(), ClaimArea, identity.ToString());
    }

    /// <summary>The claim stream a content document needs, or null when the content holds no active name.</summary>
    public EventStreamAddress? ClaimStreamOf(Uuid tenantId, NamedContentName name) =>
        name.NormalizedName is null ? null : ClaimStream(tenantId, name.NameKind, name.NormalizedName);
}

/// <summary>The name a content document claims: its kind where kinds partition names, its normalized form, its lifecycle.</summary>
/// <param name="NameKind">The partition of the name, such as a location kind; a constant for families without one.</param>
/// <param name="NormalizedName">The normalized name, or null when the content is retired and claims nothing.</param>
/// <param name="Lifecycle">The lifecycle word of the content, or null for families without one.</param>
public sealed record NamedContentName(string NameKind, string? NormalizedName, string? Lifecycle);
