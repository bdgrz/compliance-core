using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SourceUse.Handlers;
namespace Badger.Features.UserIdentities.Models;

/// <summary>What an outcome of one delivery attempt did to the delivery record.</summary>
public enum EmailChallengeOutcomeKind
{
    /// <summary>The open latest attempt was closed by the outcome.</summary>
    Closed,

    /// <summary>The same outcome was already recorded for the latest attempt; nothing changed.</summary>
    Replayed,

    /// <summary>Evidence settled an ambiguous latest attempt.</summary>
    Resolved,

    /// <summary>A newer attempt exists; the outcome is ignored and nothing changed.</summary>
    Stale,

    /// <summary>The latest attempt already holds a different outcome; nothing changed.</summary>
    Conflict,

    /// <summary>No attempt of the challenge has this identity; nothing changed.</summary>
    UnknownAttempt,
}
