using System.Text.Json;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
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
using Badger.Tests.Features.Incidents.Tests;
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
using Badger.Features.Exports.Commands;
using Badger.Features.MethodologyTemplates.Aggregates;
using Badger.Features.MethodologyTemplates.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.MethodologyTemplates.Handlers;
using Badger.Features.MethodologyTemplates.Models;
using Badger.Features.MethodologyTemplates.Readers;
using Badger.Features.MethodologyTemplates.Services;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Content.Persistence;
namespace Badger.Tests.Features.MethodologyTemplates.Tests;

public sealed class MethodologyTemplateContributionNativeTests
{
    static readonly DateTimeOffset Now = new(2026, 10, 24, 17, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRefuseContributorAndReviewerAcceptanceGivenSameUserInAnotherRole(bool reviewerAccepts)
    {
        // Arrange
        await using var scenario = new MethodologyTemplateContributionScenario(Now);
        var tenant = Uuid.CreateVersion4();
        var author = Uuid.CreateVersion4();
        var reviewer = Uuid.CreateVersion4();
        var proposal = Proposal(tenant);
        Assert.True((await scenario.ProposeAsync(proposal, author)).IsSuccess);
        var review = new ReviewTemplateContribution(Uuid.CreateVersion4(), tenant, proposal.ContributionId,
            "approved", "No identifying material remains");
        Assert.True((await scenario.ReviewAsync(review, reviewer)).IsSuccess);

        // Act
        var accepted = await scenario.AcceptAsync(new AcceptTemplateContribution(Uuid.CreateVersion4(), tenant,
            proposal.ContributionId, "Accept"), reviewerAccepts ? reviewer : author);
        var owner = await scenario.Reader.HydrateAsync(new MethodologyTemplateContribution(tenant, proposal.ContributionId), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, accepted.Error?.Kind);
        Assert.Equal(2, owner.Revision);
        Assert.Null(await scenario.Views.ShareAsync(tenant, proposal.ContributionId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldDecodeHistoricalOriginalResultsWithoutCurrentContentGivenLaterAcceptedContribution()
    {
        // Arrange
        await using var scenario = new MethodologyTemplateContributionScenario(Now);
        var tenant = Uuid.CreateVersion4();
        var author = Uuid.CreateVersion4();
        var reviewer = Uuid.CreateVersion4();
        var acceptor = Uuid.CreateVersion4();
        var proposal = Proposal(tenant);
        var review = new ReviewTemplateContribution(Uuid.CreateVersion4(), tenant, proposal.ContributionId, "approved", "Reviewed");
        var accept = new AcceptTemplateContribution(Uuid.CreateVersion4(), tenant, proposal.ContributionId, "Accepted");
        Assert.True((await scenario.ProposeAsync(proposal, author)).IsSuccess);
        Assert.True((await scenario.ReviewAsync(review, reviewer)).IsSuccess);
        Assert.True((await scenario.AcceptAsync(accept, acceptor)).IsSuccess);
        var before = await scenario.Reader.HydrateAsync(new MethodologyTemplateContribution(tenant, proposal.ContributionId), TestContext.Current.CancellationToken);
        var missing = new MissingCurrentContent(scenario.Content);
        await Assert.ThrowsAsync<ImmutableContentUnavailableException>(() =>
            new MethodologyTemplateContributionReader(scenario.Reader, missing).ReadAsync(tenant, proposal.ContributionId, TestContext.Current.CancellationToken).AsTask());
        scenario.Clock.Now = Now.AddHours(1);
        var operations = scenario.Operations(missing);

        // Act
        var proposalReplay = await HistoricalProposeAsync(operations,
            MethodologyTemplateContributionScenario.Context(proposal, author), CancellationToken.None);
        var reviewReplay = await HistoricalReviewAsync(operations,
            MethodologyTemplateContributionScenario.Context(review, reviewer), CancellationToken.None);
        var acceptReplay = await HistoricalAcceptAsync(operations,
            MethodologyTemplateContributionScenario.Context(accept, acceptor), CancellationToken.None);
        var changed = await HistoricalReviewAsync(operations,
            MethodologyTemplateContributionScenario.Context(review with { ReviewNotes = "Changed" }, reviewer), CancellationToken.None);
        var after = await scenario.Reader.HydrateAsync(new MethodologyTemplateContribution(tenant, proposal.ContributionId), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(proposalReplay.IsSuccess, proposalReplay.Error?.Message);
        Assert.True(reviewReplay.IsSuccess, reviewReplay.Error?.Message);
        Assert.True(acceptReplay.IsSuccess, acceptReplay.Error?.Message);
        Assert.Equal(RequestErrorKind.Conflict, changed.Error?.Kind);
        Assert.Equal(1, missing.CurrentReads);
        Assert.Equal(before.CommittedStreamPosition, after.CommittedStreamPosition);
    }

    [Fact]
    public async Task ShouldKeepOnlyCompactNativeContentReferencesGivenAcceptedContributionReplay()
    {
        // Arrange
        await using var scenario = new MethodologyTemplateContributionScenario(Now);
        var tenant = Uuid.CreateVersion4();
        var proposal = Proposal(tenant);
        Assert.True((await scenario.ProposeAsync(proposal, Uuid.CreateVersion4())).IsSuccess);
        Assert.True((await scenario.ReviewAsync(new ReviewTemplateContribution(Uuid.CreateVersion4(), tenant,
            proposal.ContributionId, "approved", "Reviewed"), Uuid.CreateVersion4())).IsSuccess);
        Assert.True((await scenario.AcceptAsync(new AcceptTemplateContribution(Uuid.CreateVersion4(), tenant,
            proposal.ContributionId, "Accepted"), Uuid.CreateVersion4())).IsSuccess);
        var facts = await scenario.FactsAsync(tenant);

        // Act
        var replay = new AggregateScenario<MethodologyTemplateContribution>(
            new MethodologyTemplateContribution(tenant, proposal.ContributionId)).Given(facts.ToArray()).Aggregate;
        var current = await scenario.Views.ReadAsync(tenant, proposal.ContributionId, TestContext.Current.CancellationToken);
        var share = await scenario.Views.ShareAsync(tenant, proposal.ContributionId, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(3, facts.Count);
        Assert.Equal("accepted", replay.Status);
        Assert.NotNull(replay.Content);
        foreach (var fact in facts)
        {
            Assert.IsAssignableFrom<INativeOperationFact>(fact);
            var result = fact switch
            {
                MethodologyTemplateContributionProposed proposed => proposed.OperationResult,
                MethodologyTemplateContributionReviewed reviewed => reviewed.OperationResult,
                MethodologyTemplateContributionAccepted accepted => accepted.OperationResult,
                _ => throw new InvalidOperationException(),
            };
            Assert.NotNull(result);
            Assert.Equal("mutation-result-content.v1", result.Schema);
            var original = await scenario.Content.ReadJsonAsync<MutationResultContent>(tenant.ToString(), result, ct: TestContext.Current.CancellationToken);
            Assert.Equal(UnitResult.Schema, original.Schema);
            var body = Assert.IsType<StandardResponseBody>(original.Value);
            _ = await scenario.Content.ReadJsonAsync<UnitResult>(tenant.ToString(), body.Content, ct: TestContext.Current.CancellationToken);
            var json = JsonSerializer.SerializeToElement(fact, fact.GetType());
            Assert.False(json.TryGetProperty("State", out _));
            Assert.DoesNotContain(proposal.SourceRecordId.ToString(), json.GetRawText());
            Assert.DoesNotContain(proposal.ProposedContent.Summary, json.GetRawText());
        }
        Assert.Equal(proposal.SourceRecordId, current!.SourceRecordId);
        Assert.DoesNotContain(tenant.ToString(), JsonSerializer.Serialize(share));
        Assert.DoesNotContain(proposal.SourceRecordId.ToString(), JsonSerializer.Serialize(share));
        Assert.Equal("actor@example.test", current.ProposedByDisplay);
    }

    [Theory]
    [InlineData("current", true)]
    [InlineData("current", false)]
    [InlineData("response", true)]
    [InlineData("response", false)]
    [InlineData("result", true)]
    [InlineData("result", false)]
    public async Task ShouldRetainHistoricalContributionAndRecoverGivenUnavailableOrCorruptContent(string stage,
        bool unavailable)
    {
        // Arrange
        await using var scenario = new MethodologyTemplateContributionScenario(Now);
        var tenant = Uuid.CreateVersion4();
        var author = Uuid.CreateVersion4();
        var reviewer = Uuid.CreateVersion4();
        var proposal = Proposal(tenant);
        Assert.True((await scenario.ProposeAsync(proposal, author)).IsSuccess);
        var review = new ReviewTemplateContribution(Uuid.CreateVersion4(), tenant, proposal.ContributionId,
            "approved", "Reviewed");
        var before = await scenario.Reader.HydrateAsync(new MethodologyTemplateContribution(tenant, proposal.ContributionId), TestContext.Current.CancellationToken);
        var schema = stage switch
        {
            "current" => MethodologyTemplateContributionReader.Schema,
            "response" => FirstResponses.Schema,
            _ => UnitResult.Schema,
        };
        var operations = scenario.Operations(new UnreadableSchema(scenario.Content, schema, unavailable));

        // Act
        var result = stage == "current"
            ? await HistoricalReviewAsync(operations,
                MethodologyTemplateContributionScenario.Context(review, reviewer), CancellationToken.None)
            : await HistoricalProposeAsync(operations,
                MethodologyTemplateContributionScenario.Context(proposal, author), CancellationToken.None);
        var afterFailure = await scenario.Reader.HydrateAsync(new MethodologyTemplateContribution(tenant,
            proposal.ContributionId), TestContext.Current.CancellationToken);
        var recovered = stage == "current"
            ? await scenario.ReviewAsync(review, reviewer)
            : await scenario.ProposeAsync(proposal, author);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal(unavailable, result.Error!.IsTransient);
        Assert.Equal(before.CommittedStreamPosition, afterFailure.CommittedStreamPosition);
        Assert.True(recovered.IsSuccess, recovered.Error?.Message);
    }

    [Fact]
    public async Task ShouldRefuseRetiredWritersWithoutReadGivenHistoricallyAcceptedContribution()
    {
        // Arrange
        await using var scenario = new MethodologyTemplateContributionScenario(Now);
        var tenant = Uuid.CreateVersion4();
        var author = Uuid.CreateVersion4();
        var reviewer = Uuid.CreateVersion4();
        var approver = Uuid.CreateVersion4();
        var proposal = Proposal(tenant);
        var review = new ReviewTemplateContribution(Uuid.CreateVersion4(), tenant, proposal.ContributionId,
            "approved", "Reviewed");
        var acceptance = new AcceptTemplateContribution(Uuid.CreateVersion4(), tenant, proposal.ContributionId,
            "Accepted");
        Assert.True((await scenario.ProposeAsync(proposal, author)).IsSuccess);
        Assert.True((await scenario.ReviewAsync(review, reviewer)).IsSuccess);
        Assert.True((await scenario.AcceptAsync(acceptance, approver)).IsSuccess);
        var before = await scenario.Reader.HydrateAsync(new MethodologyTemplateContribution(tenant,
            proposal.ContributionId), TestContext.Current.CancellationToken);
        var unavailable = new MissingCurrentContent(scenario.Content);
        var operations = scenario.Operations(unavailable);

        // Act
        var proposed = await new ProposeDeidentifiedTemplateContributionHandler(operations).HandleAsync(
            MethodologyTemplateContributionScenario.Context(proposal, author), CancellationToken.None);
        var reviewed = await new ReviewTemplateContributionHandler(operations).HandleAsync(
            MethodologyTemplateContributionScenario.Context(review, reviewer), CancellationToken.None);
        var accepted = await new AcceptTemplateContributionHandler(operations).HandleAsync(
            MethodologyTemplateContributionScenario.Context(acceptance, approver), CancellationToken.None);
        var after = await scenario.Reader.HydrateAsync(new MethodologyTemplateContribution(tenant,
            proposal.ContributionId), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Validation, proposed.Error?.Kind);
        Assert.Equal(RequestErrorKind.Validation, reviewed.Error?.Kind);
        Assert.Equal(RequestErrorKind.Validation, accepted.Error?.Kind);
        Assert.Equal(0, unavailable.CurrentReads);
        Assert.Equal(before.CommittedStreamPosition, after.CommittedStreamPosition);
        Assert.Equal("accepted", after.Status);
    }

    // These direct operation calls exercise retained historical fact/receipt decoding.
    // The live command handlers are retired and never invoke these services.
    static ValueTask<Result> HistoricalProposeAsync(MethodologyTemplateContributionOperations operations,
        RequestContext<ProposeDeidentifiedTemplateContribution> context, CancellationToken ct)
    {
        var request = context.Request;
        return operations.ExecuteAsync(context, request.TenantId, request.ContributionId, request.ContributionId,
            nameof(ProposeDeidentifiedTemplateContribution), false, (owner, _) => owner.PreparePropose(),
            (rules, member, display, at) => rules.Propose(request.SourceRecordId, request.SourceVersion,
                request.ProposedContent, request.DeidentificationRationale, member, display, at),
            (owner, operation, member, user, change, response, result) =>
                owner.Propose(operation, member, user, change, response, result), ct);
    }

    static ValueTask<Result> HistoricalReviewAsync(MethodologyTemplateContributionOperations operations,
        RequestContext<ReviewTemplateContribution> context, CancellationToken ct)
    {
        var request = context.Request;
        return operations.ExecuteAsync(context, request.TenantId, request.ContributionId, request.CommandId,
            nameof(ReviewTemplateContribution), true, (owner, user) => owner.PrepareReview(user),
            (rules, member, display, at) => rules.Review(rules.Revision, request.Outcome, request.ReviewNotes,
                member, display, at),
            (owner, operation, member, user, change, response, result) =>
                owner.Review(operation, member, user, request.Outcome.Trim().ToLowerInvariant(), change, response, result), ct);
    }

    static ValueTask<Result> HistoricalAcceptAsync(MethodologyTemplateContributionOperations operations,
        RequestContext<AcceptTemplateContribution> context, CancellationToken ct)
    {
        var request = context.Request;
        return operations.ExecuteAsync(context, request.TenantId, request.ContributionId, request.CommandId,
            nameof(AcceptTemplateContribution), true, (owner, user) => owner.PrepareAccept(user),
            (rules, member, display, at) => rules.Accept(rules.Revision, request.AcceptanceRationale,
                member, display, at),
            (owner, operation, member, user, change, response, result) =>
                owner.Accept(operation, member, user, change, response, result), ct);
    }

    static ProposeDeidentifiedTemplateContribution Proposal(Uuid tenant) => new(tenant, Uuid.CreateVersion4(),
        Uuid.CreateVersion4(), 1, new MethodologyTemplateRecordContent("review-access", "control", "Review access",
            "Review privileged access quarterly", []), "Removed client identity and evidence");

    sealed class UnreadableSchema(IImmutableContentStore inner, string schema, bool unavailable)
        : IImmutableContentStore
    {
        public Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid id, string contentSchema,
            string mediaType, ReadOnlyMemory<byte> bytes, CancellationToken ct = default) =>
            inner.WriteVerifiedAsync(realm, id, contentSchema, mediaType, bytes, ct);
        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference,
            CancellationToken ct = default) => reference.Schema != schema
            ? inner.ReadVerifiedAsync(realm, reference, ct) : throw (unavailable
                ? new ImmutableContentUnavailableException("The immutable contribution content is temporarily absent.")
                : new ImmutableContentIntegrityException("The immutable contribution content digest differs."));
    }

    sealed class MissingCurrentContent(IImmutableContentStore inner) : IImmutableContentStore
    {
        public int CurrentReads { get; private set; }
        public Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid contentId, string schema,
            string mediaType, ReadOnlyMemory<byte> bytes, CancellationToken ct = default) =>
            inner.WriteVerifiedAsync(realm, contentId, schema, mediaType, bytes, ct);
        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference,
            CancellationToken ct = default)
        {
            if (reference.Schema != MethodologyTemplateContributionReader.Schema)
                return inner.ReadVerifiedAsync(realm, reference, ct);
            CurrentReads++;
            return Task.FromException<ReadOnlyMemory<byte>>(new ImmutableContentUnavailableException("Missing current view"));
        }
    }
}
