using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.Readiness.Projections;

/// <summary>Identity metadata for the integrity-verified workforce roster snapshot selected as of a run.</summary>
public sealed record ReadinessWorkforceRosterSnapshotInput(Uuid SnapshotId,
    string ContentSha256, DateTimeOffset FrozenAt, long RowCount);
