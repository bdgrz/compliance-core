using Cntryl.Portia;
using Cntryl.Portia.Testing;
using ComplianceIncidentAggregate = Badger.Features.Incidents.Rules.ComplianceIncidentRules;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Persistence;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Changes.Commands;
using Badger.Features.Incidents.Aggregates;
using Badger.Features.Incidents.Commands;
using Badger.Features.Incidents.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Tests;
using Badger.Features.Content.Persistence;
namespace Badger.Tests.Features.Incidents.Tests;

public sealed class ComplianceIncidentTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid ProgramId = Uuid.CreateVersion4();
    static readonly Uuid IncidentId = Uuid.CreateVersion4();
    static readonly Uuid OwnerId = Uuid.CreateVersion4();
    static readonly Uuid RecorderId = Uuid.CreateVersion4();
    static readonly Uuid AssessorId = Uuid.CreateVersion4();
    static readonly Uuid ResolverId = Uuid.CreateVersion4();
    static readonly DateTimeOffset Now = new(2026, 10, 18, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ShouldRetainCompleteChronologyGivenMoreThanThirtyTwoGovernedIncidentVersions()
    {
        // Arrange
        var incident = RecordedIncident();

        // Act
        for (var version = 2; version <= 40; version++)
            Assert.Null(incident.Revise(incident.Revision, Content() with { Title = "Governed incident correction " + version },
                "Correct incident narrative", RecorderId, "Compliance lead", Now.AddMinutes(version)));

        // Assert
        Assert.Equal(40, incident.Current!.CurrentVersionNumber);
        Assert.Equal(40, incident.Current.Versions.Count);
        await using var fixture = new IncidentNativeFixture();
        await IncidentSeeds.WriteAsync(fixture.Writer, fixture.Content, incident);
        var read = await fixture.Incidents.ReadAsync(TenantId, ProgramId, IncidentId, TestContext.Current.CancellationToken);
        Assert.Equal(40, read.View!.Versions.Count);
        Assert.Equal(40, read.Owner.NativeSequence);
        var authority = await fixture.Content.ReadJsonAsync<ComplianceIncidentCurrentAuthority>(TenantId.ToString(),
            read.Owner.CurrentContent!, TestContext.Current.CancellationToken);
        Assert.Empty(authority.Assessments);
        await foreach (var source in fixture.Events.ReadAsync(EventStreamPattern.ForPattern(TenantId.ToString(), "compliance-incidents", IncidentId.ToString()), EventCursor.Start, CancellationToken.None))
            if (!source.Event.Metadata.IsAudit)
                Assert.True(Badger.Execution.Persistence.DomainEventPayload.Size(source.Event) < Badger.Execution.Persistence.DomainEventPayload.MaximumBytes);
    }

    [Fact]
    public async Task ShouldRetainAllGovernedReferencesGivenIncidentContentExceedsEventEnvelope()
    {
        // Arrange
        var incident = NewIncident();
        var content = Content() with
        {
            AffectedSystemIds = Enumerable.Range(0, 1000).Select(_ => Uuid.CreateVersion4()).ToArray(),
            EvidenceArtifactIds = Enumerable.Range(0, 1000).Select(_ => Uuid.CreateVersion4()).ToArray(),
        };

        // Act
        var failure = incident.Record(content, RecorderId, "Compliance lead", Now);

        // Assert
        Assert.Null(failure);
        Assert.Equal(1000, incident.Current!.Current!.Content.AffectedSystemIds.Count);
        Assert.Equal(1000, incident.Current.Current.Content.EvidenceArtifactIds.Count);
        await using var fixture = new IncidentNativeFixture();
        await IncidentSeeds.WriteAsync(fixture.Writer, fixture.Content, incident);
        var read = await fixture.Incidents.ReadAsync(TenantId, ProgramId, IncidentId, TestContext.Current.CancellationToken);
        Assert.Equal(1000, read.View!.Current!.Content.AffectedSystemIds.Count);
        Assert.Equal(1000, read.View.Current.Content.EvidenceArtifactIds.Count);
    }

    [Fact]
    public async Task ShouldRejectOversizedConcreteEventGivenIndividuallyValidIncidentFields()
    {
        // Arrange
        await using var fixture = new IncidentNativeFixture();
        var incident = NewIncident();
        Assert.Null(incident.Record(Content(), RecorderId, "Compliance lead", Now));
        var owner = new Badger.Features.Incidents.Aggregates.ComplianceIncident(TenantId, ProgramId, IncidentId);
        var frozen = await Badger.Features.Incidents.Persistence.ComplianceIncidentContentStore.FreezeAsync(fixture.Content, null, null, null, incident,
            nameof(RecordComplianceIncident), CancellationToken.None);
        var op = Badger.Features.NativeOperations.Services.OwnerProvenance.For(owner, IncidentId, nameof(RecordComplianceIncident),
            Badger.Features.AccessControl.Models.ActorReference.ForMember(RecorderId, new string('x', 500000)), IncidentId.ToString(), null,
            new string('a', 64), Now) with
        { FirstOwner = owner.Stream };
        var response = await Badger.Features.NativeOperations.Services.NativeContent.FreezeUnitAsync(fixture.Content,
            TenantId, TestContext.Current.CancellationToken);
        var first = await Badger.Features.NativeOperations.Services.FirstResponses.FreezeAsync(fixture.Content,
            TenantId.ToString(), response.Response, TestContext.Current.CancellationToken);
        var fact = ComplianceIncidentContentStore.Fact(frozen, 1, op, first, response.Result);

        // Act
        var result = owner.Append(fact, frozen, 0, 0);

        // Assert
        Assert.True(Badger.Execution.Persistence.DomainEventPayload.Size(fact) > Badger.Execution.Persistence.DomainEventPayload.MaximumBytes);
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error!.Kind);
        Assert.Empty(new AggregateScenario<Badger.Features.Incidents.Aggregates.ComplianceIncident>(owner).PendingEvents);
    }

    [Fact]
    public void ShouldRecordNativeIncidentWithoutInventingSourceReferenceGivenManualCapture()
    {
        // Arrange
        var incident = NewIncident();

        // Act
        var failure = incident.Record(Content(), RecorderId, "Compliance lead", Now);

        // Assert
        Assert.Null(failure);
        Assert.Equal("recorded", incident.Current!.Status);
        Assert.Null(incident.Current.Current!.Content.SourceSystem);
        Assert.Null(incident.Current.Current.Content.SourceIdentifier);
        Assert.Equal("confidential", incident.Current.Current.Content.HandlingClass);
        Assert.Equal(OwnerId, incident.Current.Current.Content.OwnerMemberId);
    }

    [Fact]
    public void ShouldApplyAcceptedIncidentSignificanceRuleGivenAssessment()
    {
        // Arrange
        var incident = RecordedIncident();

        // Act
        var unsupported = incident.Assess(incident.Revision, Assessment("significant",
            customerDataAffected: false, availabilitySlaAffected: false), AssessorId,
            "Compliance lead", Now.AddHours(1));
        var incompleteAssessment = Assessment("significant", customerDataAffected: true,
            availabilitySlaAffected: false) with
        {
            ScopeImpactReviewed = false,
        };
        var missingScopeReview = incident.Assess(incident.Revision, incompleteAssessment,
            AssessorId, "Compliance lead", Now.AddHours(1));
        var assessed = incident.Assess(incident.Revision, Assessment("significant",
            customerDataAffected: true, availabilitySlaAffected: false), AssessorId,
            "Compliance lead", Now.AddHours(1));

        // Assert
        Assert.Equal(CommandFailureCode.InvalidContent, Assert.IsType<CommandFailure>(unsupported).Code);
        Assert.Equal(CommandFailureCode.InvalidContent, Assert.IsType<CommandFailure>(missingScopeReview).Code);
        Assert.Null(assessed);
        Assert.Equal("significant", incident.Current!.CurrentAssessment!.Significance);
        Assert.False(incident.Current.PeriodCloseEligible);
    }

    [Fact]
    public void ShouldRequireReviewedScopeAndControlsBeforeIncidentResolutionGivenMaterialIncident()
    {
        // Arrange
        var incident = RecordedIncident();
        var workId = Uuid.CreateVersion4();
        Assert.Null(incident.Assess(incident.Revision, Assessment("significant",
            customerDataAffected: true, availabilitySlaAffected: false, followUpWorkIds: [workId]),
            AssessorId, "Compliance lead", Now.AddHours(1)));
        Assert.Null(incident.RecordSystemDescriptionDecision("no_change",
            Uuid.CreateVersion4(), "The incident response did not change the approved system description",
            ResolverId, "Compliance lead", Now.AddHours(1).AddMinutes(30)));

        // Act
        var unresolved = incident.Resolve(incident.Revision, "Contained and customer records restored", Now.AddHours(2), [Uuid.CreateVersion4()], [], ResolverId, "Compliance lead", Now.AddHours(2));
        var resolved = incident.Resolve(incident.Revision, "Contained and customer records restored", Now.AddHours(2), [Uuid.CreateVersion4()], [workId], ResolverId, "Compliance lead", Now.AddHours(2));

        // Assert
        Assert.Equal(CommandFailureCode.StateConflict, Assert.IsType<CommandFailure>(unresolved).Code);
        Assert.Null(resolved);
        Assert.Equal("resolved", incident.Current!.Status);
        Assert.Equal(workId, Assert.Single(incident.Current.Resolution!.ResolvedFollowUpWorkIds));
        Assert.Equal(workId, Assert.Single(incident.Current.Resolution.FollowUpCompletions).WorkItemId);
        Assert.True(incident.Current.PeriodCloseEligible);
    }

    [Fact]
    public void ShouldReplayIncidentAssessmentAndResolutionGivenEvents()
    {
        // Arrange
        var incident = RecordedIncident();
        Assert.Null(incident.Assess(incident.Revision, Assessment("significant",
            customerDataAffected: true, availabilitySlaAffected: false), AssessorId,
            "Compliance lead", Now.AddHours(1)));
        Assert.Null(incident.RecordSystemDescriptionDecision("no_change",
            Uuid.CreateVersion4(), "The incident response did not change the approved system description",
            ResolverId, "Compliance lead", Now.AddHours(1).AddMinutes(30)));
        Assert.Null(incident.Resolve(incident.Revision, "Contained and customer records restored", Now.AddHours(2), [Uuid.CreateVersion4()], [], ResolverId, "Compliance lead", Now.AddHours(2)));
        var events = incident.AppliedChanges.ToArray();

        // Act
        var replay = NewIncident();
        foreach (var value in events)
            replay.Apply(value);

        // Assert
        Assert.Equal("resolved", replay.Current!.Status);
        Assert.Equal(incident.Revision, replay.Current.Revision);
        Assert.Equal(incident.Current!.CurrentAssessment!.Significance,
            replay.Current.CurrentAssessment!.Significance);
        Assert.Equal(incident.Current.Resolution!.Resolution, replay.Current.Resolution!.Resolution);
    }

    static ComplianceIncidentAggregate NewIncident() => new(TenantId, ProgramId, IncidentId);

    static ComplianceIncidentAggregate RecordedIncident()
    {
        var incident = NewIncident();
        Assert.Null(incident.Record(Content(), RecorderId, "Compliance lead", Now));
        return incident;
    }

    static ComplianceIncidentContent Content() => new(null, null, null, null,
        "Payment API credential exposed", "A credential was briefly exposed and revoked",
        "security", "high", Now.AddMinutes(-30), Now, OwnerId, true, false,
        [Uuid.CreateVersion4()], "confidential", [Uuid.CreateVersion4()]);

    static ComplianceIncidentImpactAssessmentContent Assessment(string significance,
        bool customerDataAffected, bool availabilitySlaAffected,
        IReadOnlyList<Uuid> followUpWorkIds = default!) => new(significance,
        "Reviewed scope, controls, risk, evidence, and system description",
        true, true, true, true, ["scope", "control", "risk", "vendor", "evidence", "system_description"],
        [AffectedRecord("control"), AffectedRecord("system_description_section")],
        followUpWorkIds ?? [], [Uuid.CreateVersion4()], true, customerDataAffected,
        availabilitySlaAffected);

    static ComplianceIncidentAffectedRecordReference AffectedRecord(string recordType) => new(
        recordType, Uuid.CreateVersion4(), Uuid.CreateVersion4(), 1);
}
