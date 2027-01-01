using Badger.Features.Versioning.Services;
using Badger.Tests.Testing;
using System.Text.Json;
using Badger;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Retention.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Controls.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Responsibilities.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.Features.Controls.Tests;

public sealed class ControlLifecycleTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid ProgramId = Uuid.CreateVersion4();
    static readonly Uuid AuthorId = Uuid.CreateVersion4();
    static readonly Uuid OwnerId = Uuid.CreateVersion4();
    static readonly Uuid ReviewerId = Uuid.CreateVersion4();
    static readonly Uuid ApproverId = Uuid.CreateVersion4();
    static readonly DateTimeOffset Now = new(2026, 9, 30, 12, 0, 0, TimeSpan.Zero);
    static readonly DateOnly EffectiveFrom = new(2026, 10, 1);
    static readonly DateOnly SuccessorFrom = new(2027, 1, 1);
    const string Digest = "ABC123";

    [Fact]
    public void ShouldSupersedePredecessorGivenIndependentlyApprovedSuccessor()
    {
        // Arrange
        var control = Approved("LC-01");
        var predecessor = control.ApprovedVersion!.VersionId;
        Assert.Null(control.ProposeSuccessor(ProgramId, predecessor,
            Content() with { Title = "Access review v2" }, AuthorId, "Author", Now.AddHours(1)));
        var successorId = control.DraftVersionId;
        var reviewId = ReviewAndAssignOwner(control, Now.AddHours(2));

        // Act
        var result = control.Approve(ProgramId, control.Revision, Uuid.CreateVersion4(), reviewId,
            SuccessorFrom, "Successor ready.", new HashSet<Uuid> { OwnerId }, ApproverId,
            "Approver", Now.AddHours(3), impactDigest: Digest);

        // Assert
        Assert.Null(result);
        Assert.NotEqual(predecessor, successorId);
        Assert.Equal(ControlVersionIds.Sequence(control.Id, 2), successorId);
        var versions = control.ReadVersions();
        Assert.Equal(2, versions.Count);
        Assert.Equal("superseded", versions[0].Status);
        Assert.Equal(SuccessorFrom, versions[0].EffectiveUntil);
        Assert.Equal("approved", versions[1].Status);
        Assert.Equal(predecessor, versions[1].PredecessorVersionId);
        Assert.Null(versions[1].EffectiveUntil);
        Assert.Equal("Access review v2", control.ApprovedVersion!.Content.Title);
        Assert.Equal(predecessor, control.EffectiveVersion(SuccessorFrom.AddDays(-1))!.VersionId);
        Assert.Equal(successorId, control.EffectiveVersion(SuccessorFrom)!.VersionId);
        Assert.False(control.HasOpenDraft);
    }

    [Fact]
    public void ShouldRejectSuccessorProposalGivenStaleApprovedVersionOrOpenDraft()
    {
        // Arrange
        var control = Approved("LC-02");
        var current = control.ApprovedVersion!.VersionId;

        // Act
        var stale = control.ProposeSuccessor(ProgramId, Uuid.CreateVersion4(), Content(),
            AuthorId, "Author", Now.AddHours(1));
        var first = control.ProposeSuccessor(ProgramId, current, Content(), AuthorId, "Author",
            Now.AddHours(1));
        var duplicate = control.ProposeSuccessor(ProgramId, current, Content(), AuthorId,
            "Author", Now.AddHours(1));

        // Assert
        Assert.Equal(CommandFailureCode.VersionConflict, Assert.IsType<CommandFailure>(stale).Code);
        Assert.Null(first);
        Assert.Equal(CommandFailureCode.StateConflict,
            Assert.IsType<CommandFailure>(duplicate).Code);
    }

    [Fact]
    public void ShouldRejectSuccessorApprovalGivenInvalidEffectiveDateOrMissingDigest()
    {
        // Arrange
        var control = Approved("LC-03");
        Assert.Null(control.ProposeSuccessor(ProgramId, control.ApprovedVersion!.VersionId,
            Content(), AuthorId, "Author", Now.AddHours(1)));
        var reviewId = ReviewAndAssignOwner(control, Now.AddHours(2));

        // Act
        var early = control.Approve(ProgramId, control.Revision, Uuid.CreateVersion4(), reviewId,
            EffectiveFrom, "Approved", new HashSet<Uuid> { OwnerId }, ApproverId, "Approver",
            Now.AddHours(3), impactDigest: Digest);
        var undigested = control.Approve(ProgramId, control.Revision, Uuid.CreateVersion4(),
            reviewId, SuccessorFrom, "Approved", new HashSet<Uuid> { OwnerId }, ApproverId,
            "Approver", Now.AddHours(3));

        // Assert
        Assert.Equal(CommandFailureCode.InvalidContent, Assert.IsType<CommandFailure>(early).Code);
        Assert.Equal(CommandFailureCode.InvalidContent,
            Assert.IsType<CommandFailure>(undigested).Code);
        Assert.Single(control.ReadVersions());
    }

    [Fact]
    public void ShouldRejectSuccessorApprovalGivenSuccessorAuthorWithoutWaiver()
    {
        // Arrange
        var control = Approved("LC-04");
        Assert.Null(control.ProposeSuccessor(ProgramId, control.ApprovedVersion!.VersionId,
            Content(), ApproverId, "Approver", Now.AddHours(1)));
        var reviewId = ReviewAndAssignOwner(control, Now.AddHours(2));

        // Act
        var result = control.Approve(ProgramId, control.Revision, Uuid.CreateVersion4(), reviewId,
            SuccessorFrom, "Approved", new HashSet<Uuid> { OwnerId }, ApproverId, "Approver",
            Now.AddHours(3), impactDigest: Digest);

        // Assert
        Assert.Equal(CommandFailureCode.ActorProhibited, Assert.IsType<CommandFailure>(result).Code);
    }

    [Fact]
    public void ShouldRetireCurrentVersionGivenIndependentReviewAndRetainHistory()
    {
        // Arrange
        var control = Approved("LC-05");
        var version = control.ApprovedVersion!;
        var retireOn = new DateOnly(2027, 3, 1);
        Assert.Null(control.ProposeRetirement(ProgramId, version.VersionId, retireOn,
            "Replaced by an automated control.", AuthorId, "Author", Now.AddHours(1)));
        var reviewId = Uuid.CreateVersion4();
        Assert.Null(control.Review(ProgramId, control.Revision, reviewId, "accept",
            "Retirement is justified.", ReviewerId, "Reviewer", Now.AddHours(2)));
        var decisionId = Uuid.CreateVersion4();

        // Act
        var result = control.Retire(ProgramId, control.Revision, decisionId, reviewId, Digest,
            "Retire at quarter end.", ApproverId, "Approver", Now.AddHours(3));
        var successor = control.ProposeSuccessor(ProgramId, version.VersionId, Content(),
            AuthorId, "Author", Now.AddHours(4));

        // Assert
        Assert.Null(result);
        Assert.True(control.IsRetired);
        var retired = Assert.Single(control.ReadVersions());
        Assert.Equal("retired", retired.Status);
        Assert.Equal(retireOn, retired.EffectiveUntil);
        Assert.Equal(version.VersionId, control.EffectiveVersion(retireOn.AddDays(-1))!.VersionId);
        Assert.Null(control.EffectiveVersion(retireOn));
        Assert.Equal(["review", "approval", "review", "retirement"],
            control.ReadDecisions().Select(static decision => decision.Kind));
        Assert.Equal(CommandFailureCode.StateConflict,
            Assert.IsType<CommandFailure>(successor).Code);
    }

    [Fact]
    public void ShouldRejectRetirementGivenProposerApprovesOrUnreviewedProposal()
    {
        // Arrange
        var control = Approved("LC-06");
        Assert.Null(control.ProposeRetirement(ProgramId, control.ApprovedVersion!.VersionId,
            new DateOnly(2027, 3, 1), "No longer operated.", ApproverId, "Approver",
            Now.AddHours(1)));

        // Act
        var unreviewed = control.Retire(ProgramId, control.Revision, Uuid.CreateVersion4(),
            Uuid.CreateVersion4(), Digest, "Retire.", ReviewerId, "Reviewer", Now.AddHours(2));
        var reviewId = Uuid.CreateVersion4();
        Assert.Null(control.Review(ProgramId, control.Revision, reviewId, "accept",
            "Justified.", ReviewerId, "Reviewer", Now.AddHours(2)));
        var selfApproved = control.Retire(ProgramId, control.Revision, Uuid.CreateVersion4(),
            reviewId, Digest, "Retire.", ApproverId, "Approver", Now.AddHours(3));

        // Assert
        Assert.Equal(CommandFailureCode.StateConflict,
            Assert.IsType<CommandFailure>(unreviewed).Code);
        Assert.Equal(CommandFailureCode.ActorProhibited,
            Assert.IsType<CommandFailure>(selfApproved).Code);
        Assert.False(control.IsRetired);
    }

    [Fact]
    public void ShouldRejectRetirementProposalGivenEffectiveDateNotAfterVersionStart()
    {
        // Arrange
        var control = Approved("LC-07");

        // Act
        var result = control.ProposeRetirement(ProgramId, control.ApprovedVersion!.VersionId,
            EffectiveFrom, "Retire now.", AuthorId, "Author", Now.AddHours(1));

        // Assert
        Assert.Equal(CommandFailureCode.InvalidContent, Assert.IsType<CommandFailure>(result).Code);
        Assert.Null(control.PendingRetirementId);
    }

    [Fact]
    public void ShouldRejectDiscardGivenDraftWithAssignedResponsibility()
    {
        // Arrange
        var controlId = ControlRules.IdFor(TenantId, ProgramId, "LC-08");
        var control = new ControlRules(TenantId, controlId);
        Assert.True(control.Create(ProgramId, Uuid.CreateVersion4(), "LC-08", Content(),
            AuthorId, "Author", Now).IsSuccess);
        var assignmentId = Uuid.CreateVersion4();
        Assert.Null(AssignOwner(control, assignmentId, Now));
        Assert.Null(control.RevokeResponsibility(Scope(control), assignmentId, AuthorId, "Author",
            Now.AddMinutes(2), "Assigned in error"));

        // Act
        var result = control.Discard(ProgramId, 1, "Unused", AuthorId, "Author",
            Now.AddMinutes(3));

        // Assert
        Assert.Equal(CommandFailureCode.StateConflict, Assert.IsType<CommandFailure>(result).Code);
        Assert.True(control.IsVisible);
    }

    [Fact]
    public void ShouldRejectDiscardGivenSuccessorDraftOfApprovedControl()
    {
        // Arrange
        var control = Approved("LC-09");
        Assert.Null(control.ProposeSuccessor(ProgramId, control.ApprovedVersion!.VersionId,
            Content(), AuthorId, "Author", Now.AddHours(1)));

        // Act
        var result = control.Discard(ProgramId, control.Revision, "Unused", AuthorId, "Author",
            Now.AddHours(2));

        // Assert
        Assert.Equal(CommandFailureCode.StateConflict, Assert.IsType<CommandFailure>(result).Code);
    }

    [Fact]
    public async Task ShouldReplaySupersessionAndRetirementGivenRoundTrippedEvents()
    {
        // Arrange
        var source = Approved("LC-10");
        Assert.Null(source.ProposeSuccessor(ProgramId, source.ApprovedVersion!.VersionId,
            Content() with { Title = "v2" }, AuthorId, "Author", Now.AddHours(1)));
        var reviewId = ReviewAndAssignOwner(source, Now.AddHours(2));
        Assert.Null(source.Approve(ProgramId, source.Revision, Uuid.CreateVersion4(), reviewId,
            SuccessorFrom, "Approved", new HashSet<Uuid> { OwnerId }, ApproverId, "Approver",
            Now.AddHours(3), impactDigest: Digest));
        Assert.Null(source.ProposeRetirement(ProgramId, source.ApprovedVersion!.VersionId,
            new DateOnly(2027, 6, 1), "Retire", AuthorId, "Author", Now.AddHours(4)));
        var retirementReview = Uuid.CreateVersion4();
        Assert.Null(source.Review(ProgramId, source.Revision, retirementReview, "accept", "Ok",
            ReviewerId, "Reviewer", Now.AddHours(5)));
        Assert.Null(source.Retire(ProgramId, source.Revision, Uuid.CreateVersion4(),
            retirementReview, Digest, "Retire", ApproverId, "Approver", Now.AddHours(6)));
        // Act
        var replayed = await ControlNativeRuleReplay.ReadAsync(source);

        // Assert
        Assert.Equal(source.ReadVersions().Select(Key), replayed.ReadVersions().Select(Key));
        Assert.Equal(source.ReadDecisions(), replayed.ReadDecisions());
        Assert.True(replayed.IsRetired);
        Assert.Equal(2, replayed.Revision);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRefuseReviewGivenAnEarlierProposalAuthor(bool replay)
    {
        // Arrange
        var id = ControlRules.IdFor(TenantId, ProgramId, "LC-AUTHOR-REVIEW");
        var control = new ControlRules(TenantId, id);
        Assert.True(control.Create(ProgramId, Uuid.CreateVersion4(), "LC-AUTHOR-REVIEW", Content(),
            AuthorId, "Original author", Now).IsSuccess);
        Assert.Null(control.Revise(ProgramId, 1, Content() with { Title = "Another author's revision" },
            ReviewerId, "Second author", Now.AddMinutes(1)));
        if (replay)
            control = await ControlNativeRuleReplay.ReadAsync(control);
        var changes = control.AppliedChanges.Count;

        // Act
        var result = control.Review(ProgramId, 2, Uuid.CreateVersion4(), "accept", "Reviewed",
            AuthorId, "Original author", Now.AddMinutes(2));

        // Assert
        Assert.NotNull(result);
        Assert.Equal(RequestErrorKind.Forbidden, result.ToRequestError().Kind);
        Assert.Null(control.AcceptedReviewDecisionId);
        Assert.Equal(changes, control.AppliedChanges.Count);
    }

    [Fact]
    public void ShouldRefuseApprovalGivenAnEarlierProposalAuthor()
    {
        // Arrange
        var id = ControlRules.IdFor(TenantId, ProgramId, "LC-AUTHOR-APPROVE");
        var control = new ControlRules(TenantId, id);
        Assert.True(control.Create(ProgramId, Uuid.CreateVersion4(), "LC-AUTHOR-APPROVE", Content(),
            AuthorId, "Original author", Now).IsSuccess);
        Assert.Null(control.Revise(ProgramId, 1, Content() with { Title = "Another author's revision" },
            Uuid.CreateVersion4(), "Second author", Now.AddMinutes(1)));
        var reviewed = ReviewAndAssignOwner(control, Now.AddMinutes(2));
        var changes = control.AppliedChanges.Count;

        // Act
        var result = control.Approve(ProgramId, 2, Uuid.CreateVersion4(), reviewed, EffectiveFrom,
            "Approved", new HashSet<Uuid> { OwnerId }, AuthorId, "Original author", Now.AddMinutes(6));

        // Assert
        Assert.NotNull(result);
        Assert.Equal(RequestErrorKind.Forbidden, result.ToRequestError().Kind);
        Assert.False(control.IsApproved);
        Assert.Equal(changes, control.AppliedChanges.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRefuseSuccessorWithoutChangingProposalGivenPendingRetirement(bool replay)
    {
        // Arrange
        var control = Approved("LC-RETIRE-FENCE");
        var current = control.ApprovedVersion!.VersionId;
        var ends = new DateOnly(2027, 1, 1);
        Assert.Null(control.ProposeRetirement(ProgramId, current, ends, "No longer used",
            AuthorId, "Lead", Now.AddHours(1)));
        if (replay)
            control = await ControlNativeRuleReplay.ReadAsync(control);
        var retirement = control.PendingRetirementId;
        var changes = control.AppliedChanges.Count;
        var revision = control.Revision;

        // Act
        var result = control.ProposeSuccessor(ProgramId, current,
            Content() with { Title = "Conflicting successor" }, ReviewerId, "Contributor", Now.AddHours(2));

        // Assert
        Assert.NotNull(result);
        Assert.Equal(RequestErrorKind.Conflict, result.ToRequestError().Kind);
        Assert.Equal(retirement, control.PendingRetirementId);
        Assert.Equal(ends, control.PendingRetirementEffectiveUntil);
        Assert.Equal(revision, control.Revision);
        Assert.False(control.HasOpenDraft);
        Assert.Equal(changes, control.AppliedChanges.Count);
    }

    [Fact]
    public void ShouldAllowReviewGivenOnlyAnEarlierVersionWasAuthoredByReviewer()
    {
        // Arrange
        var control = Approved("LC-AUTHOR-RESET");
        Assert.Null(control.ProposeSuccessor(ProgramId, control.ApprovedVersion!.VersionId,
            Content() with { Title = "New proposal" }, ReviewerId, "New author", Now.AddHours(1)));

        // Act
        var result = control.Review(ProgramId, control.Revision, Uuid.CreateVersion4(), "accept",
            "Independent of this proposal", AuthorId, "Prior version author", Now.AddHours(2));

        // Assert
        Assert.Null(result);
        Assert.Equal(AuthorId, control.AcceptedReviewerMemberId);
    }

    static (Uuid, string, DateOnly, DateOnly?, Uuid?) Key(ControlVersionView version) =>
        (version.VersionId, version.Status, version.EffectiveFrom, version.EffectiveUntil,
            version.PredecessorVersionId);

    static ControlRules Approved(string identifier)
    {
        var controlId = ControlRules.IdFor(TenantId, ProgramId, identifier);
        var control = new ControlRules(TenantId, controlId);
        Assert.True(control.Create(ProgramId, Uuid.CreateVersion4(), identifier, Content(),
            AuthorId, "Author", Now).IsSuccess);
        var reviewId = ReviewAndAssignOwner(control, Now);
        Assert.Null(control.Approve(ProgramId, 1, Uuid.CreateVersion4(), reviewId, EffectiveFrom,
            "Ready.", new HashSet<Uuid> { OwnerId }, ApproverId, "Approver", Now.AddMinutes(3)));
        return control;
    }

    static Uuid ReviewAndAssignOwner(ControlRules control, DateTimeOffset at)
    {
        Assert.Null(AssignOwner(control, Uuid.CreateVersion4(), at));
        var reviewId = Uuid.CreateVersion4();
        Assert.Null(control.Review(ProgramId, control.Revision, reviewId, "accept", "Reviewed.",
            ReviewerId, "Reviewer", at.AddMinutes(2)));
        return reviewId;
    }

    static ResponsibilityScope Scope(ControlRules control) => new("control", control.Id,
        control.DraftVersionId, control.Revision);

    static CommandFailure? AssignOwner(ControlRules control, Uuid assignmentId,
        DateTimeOffset at) => control.AssignResponsibility(Scope(control), assignmentId, OwnerId,
        ResponsibilityType.ControlOwner, AuthorId, "Author", at.AddMinutes(1), at.AddMinutes(-1),
        null, []);

    static ControlDraftContent Content() => new("Access review", "Review access",
        "Management reviews access", "The security lead reviews access quarterly.",
        ["Dated review record"], "Security lead");
}
