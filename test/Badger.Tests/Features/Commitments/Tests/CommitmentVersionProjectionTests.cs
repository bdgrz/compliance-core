using System.Security.Claims;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Commitments.Handlers;
using Badger.Features.Commitments.Queries;
using Badger.Features.Commitments.Readers;
using Badger.Features.Commitments.Rules;
using Badger.Features.Commitments.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Features.Commitments.Aggregates;
using Badger.Features.Commitments.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Providers.Handlers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Aggregates;
namespace Badger.Tests.Features.Commitments.Tests;

public sealed class CommitmentVersionProjectionTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid ProgramId = Uuid.CreateVersion4();
    static readonly Uuid AuthorId = Uuid.CreateVersion4();
    static readonly Uuid ReviewerId = Uuid.CreateVersion4();
    static readonly DateTimeOffset Now = new(2026, 9, 20, 12, 0, 0, TimeSpan.Zero);
    static readonly Uuid DraftId = CommitmentDraft.IdFor(TenantId, ProgramId,
        "user_entity_responsibility", "CUEC-01");

    [Fact]
    public void ShouldProjectImmutableVersionAndDecisionsGivenReviewHistory()
    {
        // Arrange
        // Legacy one-step reviews retain their original immutable business-content interpretation.
        // Fresh native writes require the separate approval exercised by the next acceptance case.
        var rules = new CommitmentRules(TenantId, DraftId);
        var changesRequested = Reviewed(1, "request_changes", null, null);
        var accepted = Reviewed(2, "accept", 1, new DateOnly(2027, 1, 1));
        rules.Apply(new CommitmentDraftCreatedContent(TenantId, ProgramId, DraftId, Uuid.CreateVersion4(),
            Uuid.CreateVersion4(), "user_entity_responsibility", "CUEC-01", "First", "Context", "MSA 4.1",
            AuthorId, "Author", Now));
        rules.Apply(changesRequested);
        rules.Apply(new CommitmentDraftRevisedContent(TenantId, ProgramId, DraftId, 2, "Second", "Context", "MSA 4.2",
            AuthorId, "Author", Now.AddMinutes(1)));

        // Act
        rules.Apply(accepted);
        var version = rules.FindVersion(1);
        var decisions = rules.ReadDecisions();
        var draft = rules.DraftView();

        // Assert
        Assert.NotNull(version);
        Assert.Equal("Second", version.Statement);
        Assert.Equal(2, version.Revision);
        Assert.Equal("user_entity", version.PerformedBy);
        Assert.False(version.InternallyPerformed);
        Assert.Equal(accepted.DecisionId, version.Decision.DecisionId);
        Assert.Single(rules.ReadVersions());
        Assert.Equal(2, decisions.Count);
        Assert.Equal("effective", draft?.Status);
        Assert.Equal("verified", draft?.OwnerResolution);
        Assert.Equal("applicable", draft?.ApplicabilityResolution);
    }

    [Fact]
    public async Task ShouldProjectApprovedVersionWithVerifiedSourceGivenSeparateApproval()
    {
        // Arrange
        await using var native = new CommitmentProjectionScenario();
        var directory = new FitzCommitmentDraftDirectory(native.Kv, native.Commitments);
        var rules = new CommitmentRules(TenantId, DraftId);
        Assert.True(rules.Create(ProgramId, Uuid.CreateVersion4(), Uuid.CreateVersion4(), "user_entity_responsibility",
            "CUEC-01", "First", "Context", "MSA 4.1", AuthorId, "Author", Now).IsSuccess);
        var reviewId = Uuid.CreateVersion4();
        Assert.Null(rules.Review(ProgramId, 1, reviewId, "accept", "Customer IT", "applicable", "supported", null,
            "Verified", ReviewerId, "Reviewer", Now.AddMinutes(2), sourceVerifiedReference: "MSA 4.1", sourceEvidence: "Signed MSA v3"));
        var beforeApproval = await native.PublishAsync(rules);
        await native.ProjectAsync(directory, directory.ApplyAsync, FitzCommitmentDraftDirectory.ProjectorName, TenantId, beforeApproval);
        var pending = await directory.GetAsync(TenantId, DraftId, TestContext.Current.CancellationToken);
        var approvedId = Uuid.CreateVersion4();
        Assert.Null(rules.Approve(ProgramId, 1, approvedId, reviewId, new DateOnly(2027, 1, 1), "Approved", "digest",
            Uuid.CreateVersion4(), "Approver", Now.AddMinutes(3)));
        var approved = await native.PublishAsync(rules);
        await native.ProjectAsync(directory, directory.ApplyAsync, FitzCommitmentDraftDirectory.ProjectorName, TenantId, approved);

        // Act
        var version = await directory.GetVersionAsync(TenantId, DraftId, 1, TestContext.Current.CancellationToken);
        var decisions = await directory.ListDecisionsAsync(TenantId, DraftId, 50, null, TestContext.Current.CancellationToken);
        var draft = await directory.GetAsync(TenantId, DraftId, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("reviewed", pending?.Status);
        Assert.Equal("verified", pending?.SourceResolution);
        Assert.NotNull(version);
        Assert.Equal("verified", version.SourceResolution);
        Assert.Equal("Signed MSA v3", version.SourceEvidence);
        Assert.Equal(reviewId, version.Decision.DecisionId);
        Assert.Equal(approvedId, version.Approval?.DecisionId);
        Assert.Equal("approval", version.Approval?.Stage);
        Assert.Equal(2, decisions.Items.Length);
        Assert.Equal("effective", draft?.Status);
    }

    [Fact]
    public async Task ShouldReportLagInsteadOfAnEmptyListGivenFirstReviewNotProjected()
    {
        // Arrange
        await using var native = new CommitmentProjectionScenario();
        var directory = new FitzCommitmentDraftDirectory(native.Kv, native.Commitments);
        var rules = new CommitmentRules(TenantId, DraftId);
        Assert.True(rules.Create(ProgramId, Uuid.CreateVersion4(), Uuid.CreateVersion4(), "user_entity_responsibility",
            "CUEC-01", "First", "Context", "MSA 4.1", AuthorId, "Author", Now).IsSuccess);
        var created = await native.PublishAsync(rules);
        await native.ProjectAsync(directory, directory.ApplyAsync, FitzCommitmentDraftDirectory.ProjectorName, TenantId, created);
        var handler = new ListCommitmentDecisionsHandler(directory,
            new CommitmentVersionReadConsistency(directory, native.Commitments));
        var request = new RequestContext<ListCommitmentDecisions>(
            new ListCommitmentDecisions(TenantId, ProgramId, DraftId), new ClaimsPrincipal());
        var undecided = await handler.HandleAsync(request, TestContext.Current.CancellationToken);
        Assert.Null(rules.Review(ProgramId, 1, Uuid.CreateVersion4(), "request_changes", null, null, null, null,
            "Name the source.", ReviewerId, "Reviewer", Now.AddMinutes(2)));
        var reviewed = await native.PublishAsync(rules);

        // Act
        var lagging = await handler.HandleAsync(request, TestContext.Current.CancellationToken);
        await native.ProjectAsync(directory, directory.ApplyAsync, FitzCommitmentDraftDirectory.ProjectorName, TenantId, reviewed);
        var current = await handler.HandleAsync(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(undecided.IsSuccess, undecided.Error?.Message);
        Assert.Empty(undecided.Value.Items);
        Assert.Equal(RequestErrorKind.Conflict, lagging.Error?.Kind);
        Assert.True(lagging.Error!.IsTransient);
        Assert.True(current.IsSuccess, current.Error?.Message);
        Assert.Equal("request_changes", Assert.Single(current.Value.Items).Outcome);
    }

    static CommitmentReviewedContent Reviewed(long revision, string outcome, long? version,
        DateOnly? effectiveFrom) =>
        new(TenantId, ProgramId, DraftId, revision, Uuid.CreateVersion4(), outcome,
            version is null ? null : "Customer IT", version is null ? null : "applicable",
            version is null ? null : "supported", null, "Rationale", version, effectiveFrom,
            version is null ? null : "digest", ReviewerId, "Reviewer", Now.AddMinutes(revision * 2));

}
