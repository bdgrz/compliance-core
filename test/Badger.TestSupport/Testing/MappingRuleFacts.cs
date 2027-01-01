using System.Text.Json;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.ControlMappings.Rules;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Testing;

static class MappingRuleFacts
{
    public static OperationProvenance Root(ControlCriterionMappingRules rules, Uuid id, string kind, long? revision,
        Uuid? actor = null, DateTimeOffset? at = null) => Root(rules.Stream, id, kind, revision, actor, at);
    public static OperationProvenance Root(CriterionApplicabilityRules rules, Uuid id, string kind, long? revision,
        Uuid? actor = null, DateTimeOffset? at = null) => Root(rules.Stream, id, kind, revision, actor, at);
    static OperationProvenance Root(EventStreamAddress stream, Uuid id, string kind, long? revision, Uuid? actor,
        DateTimeOffset? at) => RootOperation.Provenance(id, kind, stream,
        ActorReference.ForMember(actor ?? Uuid.CreateVersion4(), "Tester"), revision, new string('b', 64), at ?? NativeFacts.Now);

    public static object[] Raised(ControlCriterionMappingRules rules) => RoundTrip(rules.Changes);
    public static object[] Raised(CriterionApplicabilityRules rules) => RoundTrip(rules.Changes);
    static object[] RoundTrip(IReadOnlyList<object> changes) => [.. changes.Select(change =>
        JsonSerializer.Deserialize(JsonSerializer.Serialize(change, change.GetType(), ComplianceCoreJsonMetadata.Default),
            change.GetType(), ComplianceCoreJsonMetadata.Default)!)];
    public static ControlCriterionMappingRules Replay(ControlCriterionMappingRules fresh, IEnumerable<object> changes)
    { foreach (var change in changes) fresh.Apply(change); return fresh; }
    public static CriterionApplicabilityRules Replay(CriterionApplicabilityRules fresh, IEnumerable<object> changes)
    { foreach (var change in changes) fresh.Apply(change); return fresh; }
}
