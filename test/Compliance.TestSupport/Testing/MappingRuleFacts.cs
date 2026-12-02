using System.Text.Json;
using Cntryl.Portia;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.AuditPopulations.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Processes;
using Bdgrz.Compliance.Features.ControlMappings.History;
using Bdgrz.Compliance.Features.ControlMappings.Rules;
using Bdgrz.Compliance.Features.Controls.Contracts;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.Incidents.Rules;
using Bdgrz.Compliance.Features.NamedRecords.Contracts;
using Bdgrz.Compliance.Features.NativeOperations.History;
using Bdgrz.Compliance.Features.NativeOperations.Services;
using Bdgrz.Compliance.Features.Operations.History;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Readiness.Models;
using Bdgrz.Compliance.Features.Readiness.Rules;
using Bdgrz.Compliance.Features.Remediation.Processes;
using Bdgrz.Compliance.Features.Retention.Models;
using Bdgrz.Compliance.Features.SourceFacts.Models;
using Bdgrz.Compliance.Features.SystemDescription.Projections;
using Bdgrz.Compliance.Features.Tenants.Models;
using Bdgrz.Compliance.Tests.Features.AccessControl.Tests;
using Bdgrz.Compliance.Features.NamedRecords.Processes;
using Bdgrz.Compliance.Features.NativeOperations.Models;
using Bdgrz.Compliance.Features.Providers.Projections;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
namespace Bdgrz.Compliance.Tests.Testing;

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
