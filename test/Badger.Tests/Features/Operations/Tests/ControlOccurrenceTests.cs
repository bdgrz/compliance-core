using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Commands;
using Badger.Features.Operations.Queries;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.Operations.Tests;

public sealed class ControlOccurrenceTests
{
    [Fact]
    public async Task ShouldRecordExactVersionAndUnresolvedSupportGivenCompleteAttestation()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var plan = await fixture.PlanAsync();
        var missed = (await fixture.OccurrencesAsync("missed"))[0];

        // Act
        var attested = await fixture.AsAsync(fixture.OwnerUserId, fixture.Attest(missed));

        // Assert
        Assert.Equal("submitted", attested.State);
        Assert.Equal(2, attested.Revision);
        var attestation = Assert.Single(attested.Attestations);
        Assert.Equal(fixture.ControlVersionId, attestation.ControlVersionId);
        Assert.Equal(plan.PlanVersionId, attestation.PlanVersionId);
        Assert.Equal(plan.ExpectedEvidence, attestation.ExpectedEvidence);
        Assert.Equal(missed.PeriodStart, attestation.CoveredFrom);
        Assert.Equal(missed.PeriodEnd, attestation.CoveredUntil);
        Assert.All(attestation.Evidence, evidence => Assert.Equal("unresolved", evidence.Resolution));
        Assert.Equal(new OperatingHolder("member", fixture.OwnerMemberId), attestation.PerformedBy);
        Assert.Equal(fixture.OwnerMemberId, attestation.RecorderMemberId);
    }

    [Fact]
    public async Task ShouldRejectCompletionGivenMissingSupportOrRationale()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync();
        var missed = (await fixture.OccurrencesAsync("missed"))[0];

        // Act
        // Assert
        await PersonalOccurrenceProofTransportTests.HttpAsync(fixture.Provider, fixture.OwnerUserId, fixture.Attest(missed, evidence: [new(0, "external", "https://x.example")]), RequestErrorKind.Validation);
        await PersonalOccurrenceProofTransportTests.HttpAsync(fixture.Provider, fixture.OwnerUserId, fixture.Attest(missed, "skipped", evidence: []), RequestErrorKind.Validation);
        await PersonalOccurrenceProofTransportTests.HttpAsync(fixture.Provider, fixture.OwnerUserId, fixture.Attest(missed, "partly"), RequestErrorKind.Validation);
    }

    [Fact]
    public async Task ShouldRejectAttestationGivenMemberWithoutOperatingResponsibility()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync();
        var missed = (await fixture.OccurrencesAsync("missed"))[0];

        // Act
        // Assert
        await PersonalOccurrenceProofTransportTests.HttpAsync(fixture.Provider, fixture.OutsiderUserId, fixture.Attest(missed), RequestErrorKind.Forbidden);
        await PersonalOccurrenceProofTransportTests.HttpAsync(fixture.Provider, fixture.LeadUserId, fixture.Attest(missed), RequestErrorKind.Forbidden);
    }

    [Fact]
    public async Task ShouldRejectSecondAttestationGivenConcurrentSubmission()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync(backup: new OperatingHolder("member", fixture.BackupMemberId));
        var missed = (await fixture.OccurrencesAsync("missed"))[0];
        await fixture.AsAsync(fixture.OwnerUserId, fixture.Attest(missed));

        // Act
        // Assert
        await PersonalOccurrenceProofTransportTests.HttpAsync(fixture.Provider, fixture.BackupUserId, fixture.Attest(missed), RequestErrorKind.Conflict);
    }

    [Fact]
    public async Task ShouldAttributeRecorderAndPerformerGivenOffProductPersonPerformance()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync(owner: new OperatingHolder("person", fixture.PersonId));
        var missed = (await fixture.OccurrencesAsync("missed"))[0];

        // Act
        var attested = await fixture.AsAsync(fixture.LeadUserId,
            fixture.Attest(missed, personId: fixture.PersonId));

        // Assert
        var attestation = Assert.Single(attested.Attestations);
        Assert.Equal(new OperatingHolder("person", fixture.PersonId), attestation.PerformedBy);
        Assert.Equal(fixture.LeadMemberId, attestation.RecorderMemberId);
        await PersonalOccurrenceProofTransportTests.HttpAsync(fixture.Provider, fixture.LeadUserId, fixture.Review(attested, "approved"), RequestErrorKind.Forbidden);
        await PersonalOccurrenceProofTransportTests.HttpAsync(fixture.Provider, fixture.OutsiderUserId, fixture.Attest(missed, personId: fixture.PersonId), RequestErrorKind.Forbidden);
    }

    [Fact]
    public async Task ShouldCompleteReviewAsApprovedGivenDeferredReviewIsLaterAccepted()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync();
        var missed = (await fixture.OccurrencesAsync("missed"))[0];
        var submitted = await fixture.AsAsync(fixture.OwnerUserId, fixture.Attest(missed));
        var deferred = await fixture.AsAsync(fixture.ReviewerUserId, fixture.Review(submitted, "deferred"));

        // Act
        var accepted = await fixture.AsAsync(fixture.ReviewerUserId, fixture.Review(deferred, "accepted"));

        // Assert
        Assert.Equal("deferred", deferred.State);
        Assert.Equal("approved", accepted.State);
        Assert.Equal(["deferred", "approved"], accepted.Reviews.Select(static review => review.Outcome));
        var reviewerWork = await fixture.AsAsync(fixture.ReviewerUserId,
            new ListMyControlWork(fixture.TenantId, fixture.ProgramId));
        Assert.DoesNotContain(reviewerWork.Items, item => item.SourceId == submitted.OccurrenceId);
    }

    [Fact]
    public async Task ShouldSeparatePerformanceFromIndependentReviewGivenSubmission()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync();
        var missed = (await fixture.OccurrencesAsync("missed"))[0];
        var submitted = await fixture.AsAsync(fixture.OwnerUserId, fixture.Attest(missed));
        await PersonalOccurrenceProofTransportTests.HttpAsync(fixture.Provider, fixture.OwnerUserId, fixture.Review(submitted, "approved"), RequestErrorKind.Forbidden);
        await PersonalOccurrenceProofTransportTests.HttpAsync(fixture.Provider, fixture.OutsiderUserId, fixture.Review(submitted, "approved"), RequestErrorKind.Forbidden);

        // Act
        var reviewed = await fixture.AsAsync(fixture.ReviewerUserId,
            fixture.Review(submitted, "approved"));

        // Assert
        Assert.Equal("approved", reviewed.State);
        var review = Assert.Single(reviewed.Reviews);
        Assert.Equal(submitted.Attestations[0].AttestationId, review.AttestationId);
        Assert.Equal(fixture.ReviewerMemberId, review.ReviewerMemberId);
        var reviewerWork = await fixture.AsAsync(fixture.ReviewerUserId,
            new ListMyControlWork(fixture.TenantId, fixture.ProgramId));
        Assert.DoesNotContain(reviewerWork.Items, item => item.SourceId == submitted.OccurrenceId);
    }

    [Fact]
    public async Task ShouldAllowWaivedSelfReviewGivenExactAttestationScope()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync(owner: new OperatingHolder("person", fixture.PersonId));
        var missed = (await fixture.OccurrencesAsync("missed"))[0];
        var submitted = await fixture.AsAsync(fixture.LeadUserId,
            fixture.Attest(missed, personId: fixture.PersonId));
        var attestation = submitted.Attestations[0];
        var waiverId = await fixture.ApprovedWaiverAsync(new SeparationOfDutiesWaiverScope(
            SeparationOfDutiesRecordTypes.ControlOccurrence, submitted.OccurrenceId,
            attestation.AttestationId, attestation.Version, SeparationOfDutiesActions.Review),
            fixture.LeadMemberId);

        // Act
        var reviewed = await fixture.AsAsync(fixture.LeadUserId,
            fixture.Review(submitted, "approved", waiverId: waiverId));

        // Assert
        Assert.Equal(waiverId, reviewed.Reviews[0].SeparationOfDutiesWaiverId);
    }

    [Fact]
    public async Task ShouldKeepCorrectionHistoryGivenReturnedAttestation()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync();
        var missed = (await fixture.OccurrencesAsync("missed"))[0];
        var submitted = await fixture.AsAsync(fixture.OwnerUserId, fixture.Attest(missed));
        var returned = await fixture.AsAsync(fixture.ReviewerUserId,
            fixture.Review(submitted, "returned"));

        // Act
        var corrected = await fixture.AsAsync(fixture.OwnerUserId, new CorrectControlAttestation(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, fixture.ControlId, returned.OccurrenceId,
            returned.Revision, "complete", DateTimeOffset.UtcNow.AddMinutes(-1), null, null,
            "Added the missing ticket.", null, OperationsFixture.FullSupport,
            "Reviewer found the removal ticket missing."));

        // Assert
        Assert.Equal("submitted", corrected.State);
        Assert.Equal(2, corrected.Attestations.Count);
        Assert.Equal(corrected.Attestations[0].AttestationId,
            corrected.Attestations[1].SupersedesAttestationId);
        Assert.Equal("Reviewer found the removal ticket missing.",
            corrected.Attestations[1].CorrectionReason);
        Assert.Equal("returned", Assert.Single(corrected.Reviews).Outcome);
        await PersonalOccurrenceProofTransportTests.HttpAsync(fixture.Provider, fixture.ReviewerUserId, fixture.Review(corrected, "approved") with
        {
            AttestationId = corrected.Attestations[0].AttestationId,
        }, RequestErrorKind.Conflict);
    }

    [Fact]
    public async Task ShouldRecordRequestedActionsGivenActionRequestedReview()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync();
        var missed = (await fixture.OccurrencesAsync("missed"))[0];
        var submitted = await fixture.AsAsync(fixture.OwnerUserId, fixture.Attest(missed));
        await PersonalOccurrenceProofTransportTests.HttpAsync(fixture.Provider, fixture.ReviewerUserId, fixture.Review(submitted, "action_requested"), RequestErrorKind.Validation);

        // Act
        var reviewed = await fixture.AsAsync(fixture.ReviewerUserId,
            fixture.Review(submitted, "action_requested", ["Automate leaver removal."]));

        // Assert
        Assert.Equal("action_requested", reviewed.State);
        Assert.Equal(["Automate leaver removal."], reviewed.Reviews[0].RequestedActions);
    }

    [Fact]
    public async Task ShouldOpenEventDrivenOccurrenceGivenTriggerAndRejectRecurringControl()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync(cadence: new ControlCadence("event_driven",
            Trigger: "a production change ships", DueWithinDays: 2));

        // Act
        var opened = await fixture.AsAsync(fixture.OwnerUserId, fixture.Open("Release 4.2", fixture.Today));

        // Assert
        Assert.Equal("event_driven", opened.Kind);
        Assert.Equal("open", opened.State);
        Assert.Equal(fixture.Today.AddDays(2), opened.DueOn);
        Assert.Equal(opened.OccurrenceId, Assert.Single(await fixture.OccurrencesAsync()).OccurrenceId);
        await fixture.Scenario(fixture.OutsiderUserId).When(fixture.Open("Release 4.3", fixture.Today), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Forbidden);
    }

    [Fact]
    public async Task ShouldRejectOpeningGivenRecurringCadence()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync();

        await fixture.Scenario(fixture.OwnerUserId)
            // Act
            .When(fixture.Open("Extra run", fixture.Today), TestContext.Current.CancellationToken)
            // Assert
            .ExpectFailure(RequestErrorKind.Conflict);
    }
}
