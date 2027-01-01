using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.UserIdentities.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Boundaries.Models;

/// <summary>Compact current or immutable historical source identity; content stays in its native owner history.</summary>
public sealed record BoundaryDirectoryIdentity(BoundaryAuthorityHeader Header, long NativeSequence,
    Uuid? VersionId = null, DateOnly? EffectiveFrom = null, Uuid? DecisionId = null, DateTimeOffset? DecidedAt = null);
