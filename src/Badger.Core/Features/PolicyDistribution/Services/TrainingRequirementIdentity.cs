using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Work.Rules;
using Badger.Features.Providers.Projections;
namespace Badger.Features.PolicyDistribution.Services;

/// <summary>
///     The stable identity of a training requirement: the tenant, the program and the normalized identifier. The
///     algorithm is the one the retired catalog published, so every id that was ever published stays valid.
/// </summary>
public static class TrainingRequirementIdentity
{
    /// <summary>The identifier as the identity sees it: trimmed and upper-cased invariantly.</summary>
    public static string NormalizeIdentifier(string? identifier) =>
        identifier?.Trim().ToUpperInvariant() ?? string.Empty;

    /// <summary>The deterministic requirement id: a nested UUIDv5 over the tenant, the program and the identifier.</summary>
    public static Uuid IdFor(Uuid tenantId, Uuid programId, string identifier) =>
        Uuid.CreateVersion5(Uuid.CreateVersion5(tenantId, programId.ToString()),
            "training:" + NormalizeIdentifier(identifier));

    /// <summary>True when the normalized identifier has 1 to 80 ASCII letters, digits, hyphens, underscores or periods.</summary>
    public static bool IsValidIdentifier(string normalized) =>
        normalized.Length is >= 1 and <= 80 && normalized.All(static c =>
            char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c) || c is '-' or '_' or '.');
}
