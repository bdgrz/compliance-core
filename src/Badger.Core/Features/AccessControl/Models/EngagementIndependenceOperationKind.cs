using System.Text.Json.Serialization;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Models;

/// <summary>The kind of engagement independence operation a frozen intent admits.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<EngagementIndependenceOperationKind>))]
public enum EngagementIndependenceOperationKind
{
    /// <summary>The acceptance of a draft engagement with its proposed professional team.</summary>
    [JsonStringEnumMemberName("acceptance")]
    Acceptance,

    /// <summary>One positive actual staff assignment to an accepted engagement.</summary>
    [JsonStringEnumMemberName("staff_assignment")]
    StaffAssignment,
}
