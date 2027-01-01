using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Processes.Models;
namespace Badger.Features.Tenants.Models;

/// <summary>One provider send attempt of an invitation and the result the provider returned for it.</summary>
public sealed record TenantInvitationDeliveryAttempt(Uuid AttemptId, DateTimeOffset StartedAt, string Result,
    string? FailureCode, DateTimeOffset? ResultAt)
{
    /// <summary>The send began but no result was stored; a resume records an unknown outcome without resending.</summary>
    public const string InFlight = "in_flight";

    /// <summary>The provider accepted the message.</summary>
    public const string Accepted = "accepted";

    /// <summary>The send definitely failed.</summary>
    public const string Rejected = "rejected";

    /// <summary>The provider may have accepted the message; never resend this attempt automatically.</summary>
    public const string Unknown = "unknown";
}
