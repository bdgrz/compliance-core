using Cntryl.Portia;
using SystemDescriptionAggregate = Badger.Features.SystemDescription.Aggregates.SystemDescription;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Changes.Models;
using Badger.Features.Changes.Services;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.SystemDescription.Services;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Changes.Aggregates;
using Badger.Features.Changes.Commands;
using Badger.Features.Changes.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Incidents.Aggregates;
using Badger.Features.Incidents.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Handlers;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Events;
using Badger.Features.SystemDescription.Readers;
namespace Badger.Features.Changes.Reactors;

public sealed partial class SystemDescriptionDecisionReactor(
    IRequestBus bus, IAggregateReader reader,
    SystemDescriptionReader descriptions, IImmutableContentStore content,
    ISystemDescriptionDecisionCorrelationReader assessments)
    : IReactor,
      IReactorHandler<SystemDescriptionApproved>,
      IReactorHandler<SystemDescriptionNoChangeRecorded>
{
    public const string WorkloadName = "SystemDescriptionImpactDecisionsV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<SystemDescriptionApproved> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        ValidateSource(context.Source.Stream, ev.TenantId, ev.ProgramId, ev.SystemDescriptionId);
        var description = await descriptions.ReadAsync(ev.TenantId, ev.ProgramId, ev.SystemDescriptionId, ct).ConfigureAwait(false);
        RequireSource(description, context.Source.Stream, ev);
        if (ev.ChangeCount == 0)
            return Result.Success;
        var approval = ((SystemDescriptionApprovedBody)await SystemDescriptionContent.ReadMutationAsync(content, ev, ct).ConfigureAwait(false)).Approval;
        var selected = await descriptions.VersionSourceAsync(ev.TenantId, ev.ProgramId, ev.SystemDescriptionId, approval.VersionId, ct).ConfigureAwait(false);
        var version = selected?.Version;
        if (selected is null || selected.ApprovalSource != NativeFactReference.Of(description.Stream, ev) || selected.Approval != approval || version is null || version.Status != "approved" ||
            description.FindApproval(approval.VersionId) != approval ||
            version.Version != approval.Version || version.TenantId != ev.TenantId ||
            version.ProgramId != ev.ProgramId)
            throw new InvalidOperationException(
                "An approved description reaction must use the exact committed approval and version.");

        foreach (var changeId in version.Content.SignificantChangeIds.OrderBy(
                     static id => id.ToString(), StringComparer.Ordinal))
        {
            // The approval decides the latest assessment made before it. A later one never changes this command; the
            // owner answers superseded when the decided assessment was replaced.
            var assessment = (await assessments.ListChangeAssessmentsAsync(ev.TenantId, ev.ProgramId, changeId, ct)
                .ConfigureAwait(false)).LastOrDefault(item => item.AssessedAt <= approval.ApprovedAt);
            if (assessment is not { RequiresSystemDescriptionReview: true })
                continue;
            var correlated = SystemDescriptionDecisionCorrelation.Find(description, ev.TenantId,
                ev.ProgramId, changeId, version.SystemDescriptionVersionId,
                version.SystemDescriptionVersionId, "approved_successor");
            if (correlated is null)
                throw new InvalidOperationException(
                    "An approved description does not retain an exact change correlation.");
            await ImpactReactionOutcomes.SendAsync(bus, new RecordSignificantChangeSystemDescriptionDecision(
                EffectIdentity.CommandId(ev.Metadata.EventId, "change:system-description-decision", $"{ev.TenantId}:{changeId}", null),
                ev.TenantId, ev.ProgramId, changeId, assessment.ContentVersion,
                ev.SystemDescriptionId, version.SystemDescriptionVersionId,
                correlated.DecisionId, correlated.Decision, assessment.AssessmentSha256),
                context, ct).ConfigureAwait(false);
        }

        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IReactorContext<SystemDescriptionNoChangeRecorded> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        ValidateSource(context.Source.Stream, ev.TenantId, ev.ProgramId, ev.SystemDescriptionId);
        var description = await descriptions.ReadAsync(ev.TenantId, ev.ProgramId, ev.SystemDescriptionId, ct).ConfigureAwait(false);
        RequireSource(description, context.Source.Stream, ev);
        if (ev.ChangeCount == 0)
            return Result.Success;
        var decision = ((SystemDescriptionNoChangeRecordedBody)await SystemDescriptionContent.ReadMutationAsync(content, ev, ct).ConfigureAwait(false)).Decision;
        if (description.FindVersion(decision.VersionId) is not { } version ||
            description.NoChangeDecisions.FirstOrDefault(item =>
                item.VersionId == decision.VersionId && item.ChangeId == decision.ChangeId)
                != decision ||
            version.Content.PeriodChanges.FirstOrDefault(change =>
                change.ChangeId == decision.ChangeId) is not { IsMaterial: false } decided)
            throw new InvalidOperationException(
                "A no-change reaction must use the exact committed period-change decision.");

        var change = await reader.HydrateAsync(new SignificantChange(ev.TenantId,
            ev.ProgramId, decision.ChangeId), ct).ConfigureAwait(false);
        var incident = await reader.HydrateAsync(new ComplianceIncident(ev.TenantId,
            ev.ProgramId, decision.ChangeId), ct).ConfigureAwait(false);
        if (change.Revision > 0 && incident.Header?.ProgramId == ev.ProgramId)
            throw new InvalidOperationException(
                "A no-change decision ambiguously identifies both a change and an incident.");

        // The decision fact names the exact assessment it decided, so a later assessment never changes the command.
        var changeAssessment = (await assessments.ListChangeAssessmentsAsync(ev.TenantId,
            ev.ProgramId, decision.ChangeId, ct).ConfigureAwait(false)).LastOrDefault(Decided);
        var incidentAssessment = (await assessments.ListIncidentAssessmentsAsync(ev.TenantId,
            ev.ProgramId, decision.ChangeId, ct).ConfigureAwait(false)).LastOrDefault(Decided);

        var decisionId = SystemDescriptionDecisionCorrelation.NoChangeDecisionId(
            decision.VersionId, decision.ChangeId);
        if (changeAssessment is { RequiresSystemDescriptionReview: true } decidedChangeAssessment)
        {
            var correlated = SystemDescriptionDecisionCorrelation.Find(description, ev.TenantId,
                ev.ProgramId, decision.ChangeId, decision.VersionId, decisionId, "no_change",
                decidedChangeAssessment.AssessmentSha256);
            if (correlated is null)
                throw new InvalidOperationException(
                    "A no-change decision does not retain an exact change correlation.");
            await ImpactReactionOutcomes.SendAsync(bus, new RecordSignificantChangeSystemDescriptionDecision(
                EffectIdentity.CommandId(ev.Metadata.EventId, "change:system-description-decision", $"{ev.TenantId}:{decision.ChangeId}", null),
                ev.TenantId, ev.ProgramId, decision.ChangeId,
                decidedChangeAssessment.ContentVersion, ev.SystemDescriptionId,
                decision.VersionId, decisionId, "no_change",
                decidedChangeAssessment.AssessmentSha256), context, ct)
                .ConfigureAwait(false);
            return Result.Success;
        }

        if (incidentAssessment is { RequiresSystemDescriptionReview: true } decidedIncidentAssessment)
        {
            var correlated = SystemDescriptionDecisionCorrelation.Find(description, ev.TenantId,
                ev.ProgramId, decision.ChangeId, decision.VersionId, decisionId, "no_change",
                decidedIncidentAssessment.AssessmentSha256);
            if (correlated is null)
                throw new InvalidOperationException(
                    "A no-change decision does not retain an exact incident correlation.");
            await ImpactReactionOutcomes.SendAsync(bus, new RecordComplianceIncidentSystemDescriptionDecision(
                EffectIdentity.CommandId(ev.Metadata.EventId, "incident:system-description-decision",
                    $"{ev.TenantId}:{decision.ChangeId}", null),
                ev.TenantId, ev.ProgramId, decision.ChangeId,
                decidedIncidentAssessment.ContentVersion, ev.SystemDescriptionId,
                decision.VersionId, decisionId, decidedIncidentAssessment.AssessmentSha256),
                context, ct).ConfigureAwait(false);
        }

        return Result.Success;

        bool Decided(ComplianceImpactAssessmentCorrelation item) =>
            string.Equals(item.AssessmentSha256, decided.AssessmentSha256, StringComparison.Ordinal);
    }

    static void RequireSource(SystemDescriptionReadSnapshot description, EventStreamAddress stream, DomainEvent source)
    {
        var actual = description.Facts.SingleOrDefault(fact => fact.Metadata.EventId == source.Metadata.EventId);
        if (actual is null)
            throw new ImmutableContentUnavailableException("The exact system-description decision source is not visible yet.");
        if (actual.GetType() != source.GetType() || NativeFactReference.Of(stream, actual) != NativeFactReference.Of(stream, source) ||
            ContentDigest.Sha256(actual, actual.GetType()) != ContentDigest.Sha256(source, source.GetType()))
            throw new ImmutableContentIntegrityException("The decision reaction differs from its exact native source fact.");
    }

    static void ValidateSource(EventStreamAddress source, Uuid tenantId, Uuid programId,
        Uuid descriptionId)
    {
        if (source.Realm != tenantId.ToString() ||
            source != new SystemDescriptionAggregate(tenantId, programId, descriptionId).Stream)
            throw new InvalidOperationException(
                "A system-description decision reaction must originate from its tenant-owned aggregate.");
    }
}
