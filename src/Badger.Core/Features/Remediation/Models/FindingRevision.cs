using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Evidence.Models;
namespace Badger.Features.Remediation.Models;

/// <summary>The validated terms of a finding triage revision.</summary>
public sealed record FindingRevision(string Severity, Uuid OwnerMemberId, DateOnly DueOn, string AffectedScope,
    string? RootCause, string Reason, ActorReference RevisedBy, DateTimeOffset RevisedAt);
