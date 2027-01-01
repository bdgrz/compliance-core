using System.Text.Json;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Commitments.Contracts;
using Badger.Features.Commitments.Services;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Rules;
using Badger.Features.Providers.Services;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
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
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.Incidents.Tests;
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
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Commitments.Aggregates;
using Badger.Features.Commitments.Commands;
using Badger.Features.Commitments.Events;
using Badger.Features.Commitments.Handlers;
using Badger.Features.Commitments.Models;
using Badger.Features.Content.Persistence;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.Commitments.Tests;

public sealed class CommitmentDraftOwnerTests
{
    [Fact]
    public async Task ShouldRefuseOnlyMissingOrConflictingTargetGivenPrepareAcrossLifecycle()
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        var empty = await scenario.OwnerAsync();
        var emptyCreate = empty.Prepare(scenario.Program, true);
        var emptyChange = empty.Prepare(scenario.Program, false);
        Assert.True((await scenario.CreateDraftAsync()).IsSuccess);
        var created = await scenario.OwnerAsync();

        // Act
        var duplicate = created.Prepare(scenario.Program, true);
        var otherProgram = created.Prepare(Uuid.CreateVersion4(), false);
        var matching = created.Prepare(scenario.Program, false);

        // Assert
        Assert.True(emptyCreate.IsSuccess);
        Assert.Equal(RequestErrorKind.NotFound, emptyChange.Error!.Kind);
        Assert.Equal(RequestErrorKind.Conflict, duplicate.Error!.Kind);
        Assert.Equal(RequestErrorKind.NotFound, otherProgram.Error!.Kind);
        Assert.True(matching.IsSuccess);
    }

    [Fact]
    public async Task ShouldReturnOriginalCreateWithoutNewFactGivenExactRetryAfterLaterRevisions()
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        var first = await scenario.CreateDraftAsync();
        Assert.True(first.IsSuccess, first.Error?.Message);
        Assert.True((await scenario.ReviseAsync(Uuid.CreateVersion4(), 1, "Statement 2")).IsSuccess);
        Assert.True((await scenario.ReviseAsync(Uuid.CreateVersion4(), 2, "Statement 3")).IsSuccess);

        // Act
        var retry = await scenario.CreateDraftAsync();
        var facts = await scenario.Source.FactsAsync(scenario.Tenant, scenario.Id);
        var owner = await scenario.OwnerAsync();

        // Assert
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.Equal(first.Value, retry.Value);
        Assert.Equal(3, facts.Count);
        Assert.Equal(3L, owner.Revision);
    }

    [Fact]
    public async Task ShouldReturnOriginalRevisionAndRefuseChangedIntentGivenRetryAfterLaterRevision()
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        Assert.True((await scenario.CreateDraftAsync()).IsSuccess);
        var command = Uuid.CreateVersion4();
        Assert.True((await scenario.ReviseAsync(command, 1, "Statement 2")).IsSuccess);
        Assert.True((await scenario.ReviseAsync(Uuid.CreateVersion4(), 2, "Statement 3")).IsSuccess);

        // Act
        var retry = await scenario.ReviseAsync(command, 1, "Statement 2");
        var changed = await scenario.ReviseAsync(command, 1, "Different statement");
        var facts = await scenario.Source.FactsAsync(scenario.Tenant, scenario.Id);
        var owner = await scenario.OwnerAsync();

        // Assert
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.False(changed.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, changed.Error!.Kind);
        Assert.Equal(3, facts.Count);
        Assert.Equal(3L, owner.Revision);
    }

    [Fact]
    public async Task ShouldAppendNothingGivenStaleRevisionOrBlankStatement()
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        Assert.True((await scenario.CreateDraftAsync()).IsSuccess);

        // Act
        var stale = await scenario.ReviseAsync(Uuid.CreateVersion4(), 7, "Statement 2");
        var invalid = await scenario.ReviseAsync(Uuid.CreateVersion4(), 1, " ");
        var facts = await scenario.Source.FactsAsync(scenario.Tenant, scenario.Id);
        var owner = await scenario.OwnerAsync();

        // Assert
        Assert.False(stale.IsSuccess);
        Assert.False(invalid.IsSuccess);
        Assert.Single(facts);
        Assert.Equal(1L, owner.Revision);
    }

    [Fact]
    public async Task ShouldRefuseCompetingAppendWithoutFactGivenStalePreparedSequenceOrPosition()
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        Assert.True((await scenario.CreateDraftAsync()).IsSuccess);
        var owner = await scenario.OwnerAsync();
        var rules = await scenario.Source.Commitments.RulesAsync(scenario.Tenant, scenario.Program, scenario.Id,
            TestContext.Current.CancellationToken);
        var before = rules.Authority(owner.Header!);
        var member = RbacIds.Member(scenario.Tenant, Uuid.CreateVersion4());
        var command = Uuid.CreateVersion4();
        Assert.Null(rules.Review(scenario.Program, 1, command, "accept", "Owner", "applicable", "supported", null,
            "Reviewed", member, "Reviewer", scenario.Source.Clock.Now, sourceVerifiedReference: "MSA", sourceEvidence: "Signed MSA checked"));
        var mutation = new CommitmentMutationContent(rules.PendingChanges.ToArray());
        var operation = OwnerProvenance.For(owner, command, nameof(ReviewCommitmentDraft), ActorReference.ForMember(member, "Reviewer"),
            scenario.Id.ToString(), 1, AuthoredIntentDigest.Compute(new ReviewCommitmentDraft(command, scenario.Tenant, scenario.Program,
                scenario.Id, 1, "accept", "Reviewed", "Owner", "applicable", "supported", SourceVerifiedReference: "MSA", SourceEvidence: "Signed MSA checked")),
            scenario.Source.Clock.Now);
        var fact = Assert.IsType<CommitmentReviewed>(await CommitmentSeeds.FreezeAsync(scenario.Source.Content, rules,
            mutation, operation, 2, TestContext.Current.CancellationToken));
        var after = rules.Authority(fact.Header);
        var preparedSequence = owner.NativeSequence;
        var preparedPosition = owner.CommittedStreamPosition;

        // Act
        var staleSequence = owner.Append(fact, preparedSequence - 1, preparedPosition, mutation, before, after);
        var stalePosition = owner.Append(fact, preparedSequence, preparedPosition + 1, mutation, before, after);
        var sequenceAfterRefusals = owner.NativeSequence;
        var accepted = owner.Append(fact, preparedSequence, preparedPosition, mutation, before, after);
        var competing = owner.Append(fact, preparedSequence, preparedPosition, mutation, before, after);
        var raised = new AggregateScenario<CommitmentDraft>(owner).PendingEvents.Count;

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, staleSequence.Error!.Kind);
        Assert.True(staleSequence.Error.IsTransient);
        Assert.Equal(RequestErrorKind.Conflict, stalePosition.Error!.Kind);
        Assert.True(stalePosition.Error.IsTransient);
        Assert.Equal(1L, sequenceAfterRefusals);
        Assert.True(accepted.IsSuccess, accepted.Error?.Message);
        Assert.Equal(2L, owner.NativeSequence);
        Assert.False(competing.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, competing.Error!.Kind);
        Assert.Equal(2L, owner.NativeSequence);
        Assert.Equal(1, raised);
    }

    sealed class Scenario : IAsyncDisposable
    {
        public CommitmentSourceFixture Source { get; } = new();
        public Uuid Tenant { get; } = Uuid.CreateVersion4();
        public Uuid Program { get; } = Uuid.CreateVersion4();
        public Uuid Service { get; } = Uuid.CreateVersion4();
        public Uuid Author { get; } = Uuid.CreateVersion4();
        public Uuid Id => CommitmentDraft.IdFor(Tenant, Program, "service_commitment", "OWNER");
        public CreateCommitmentDraft Request => new(Id, Tenant, Program, Service, "service_commitment", "OWNER", "Statement 1", "Context", "MSA");
        public static async Task<Scenario> CreateAsync()
        {
            var scenario = new Scenario();
            var service = new ProductClientServiceRules(scenario.Tenant, scenario.Service);
            Assert.True(service.Create(scenario.Program, "Service", "Purpose", "Owner", scenario.Author,
                "Author", scenario.Source.Clock.Now).IsSuccess);
            await ProductClientServiceSeeds.WriteAsync(scenario.Source.Reader, scenario.Source.Writer, scenario.Source.Events, scenario.Source.Content, service);
            return scenario;
        }
        public ValueTask<Result<CommitmentDraftRegistration>> CreateDraftAsync() =>
            new CreateCommitmentDraftHandler(Source.Operations(), new ProviderSource(Source.Reader, Source.Content))
                .HandleAsync(CommitmentSourceFixture.Context(Request, Author), CancellationToken.None);
        public ValueTask<Result> ReviseAsync(Uuid command, long expectedRevision, string statement) =>
            new ReviseCommitmentDraftHandler(Source.Operations()).HandleAsync(CommitmentSourceFixture.Context(
                new ReviseCommitmentDraft(command, Tenant, Program, Id, expectedRevision, statement, "Context", "MSA"), Author),
                CancellationToken.None);
        public async Task<CommitmentDraft> OwnerAsync() => await Source.Reader.HydrateAsync(new CommitmentDraft(Tenant, Id));
        public ValueTask DisposeAsync() => Source.DisposeAsync();
    }
}
