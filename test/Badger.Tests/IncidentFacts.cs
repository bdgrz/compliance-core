using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Events;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Tests.Testing;
namespace Badger.Tests;

/// <summary>Pure-rule incident test conveniences; no native acceptance or production source proof is manufactured.</summary>
static class IncidentFacts
{
    /// <summary>A pure-rule fixture completion carrying a well-formed proof shape of a corrective-action completion.</summary>
    public static ComplianceIncidentFollowUpCompletionView Completion(ComplianceIncidentRules incident, Uuid workItemId) =>
        new(workItemId, new SourceFactProof<CorrectiveActionCompletedV2>(
            new EventStreamAddress(incident.Stream.Realm, CorrectiveAction.Area, Uuid.CreateVersion4().ToString()),
            Uuid.CreateVersion4(), 2, 3, EventKind.Of(typeof(CorrectiveActionCompletedV2)), new string('d', 64),
            new ImmutableContentRef(Uuid.CreateVersion4(), new string('b', 64), 2, "application/json", "source-fact-locator.v1"), 30, 20));

    public static CommandFailure? Revise(this ComplianceIncidentRules incident, long expectedRevision,
        ComplianceIncidentContent content, string changeReason, Uuid actorMemberId, string actorDisplay,
        DateTimeOffset at) => incident.Revise(expectedRevision, content, changeReason, actorMemberId, actorDisplay, at);

    public static CommandFailure? Assess(this ComplianceIncidentRules incident, long expectedRevision,
        ComplianceIncidentImpactAssessmentContent content, Uuid assessorMemberId, string assessorDisplay,
        DateTimeOffset at) => incident.Assess(expectedRevision, content, assessorMemberId, assessorDisplay, at);

    public static CommandFailure? RecordSystemDescriptionDecision(this ComplianceIncidentRules incident, string decision,
        Uuid decisionId, string rationale, Uuid actorMemberId, string actorDisplay, DateTimeOffset at) =>
        incident.RecordSystemDescriptionDecision(decision, decisionId, rationale, actorMemberId, actorDisplay, at);

    public static CommandFailure? Resolve(this ComplianceIncidentRules incident, long expectedRevision, string resolution,
        DateTimeOffset resolvedAt, IReadOnlyList<Uuid> evidenceArtifactIds, IReadOnlyList<Uuid> followUpWorkIds,
        Uuid resolverMemberId, string resolverDisplay, DateTimeOffset at) => incident.Resolve(expectedRevision,
        new VerifiedIncidentResolution(resolution, resolvedAt, evidenceArtifactIds,
            followUpWorkIds.Select(id => Completion(incident, id)).ToArray()), resolverMemberId, resolverDisplay, at);
}
