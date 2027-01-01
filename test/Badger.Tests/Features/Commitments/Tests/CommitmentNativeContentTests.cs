using System.Text.Json;
using Badger.Tests.Testing;
using Cntryl.Portia;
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

public sealed class CommitmentNativeContentTests
{
    [Fact]
    public async Task ShouldFreezeOriginalEmailReferenceGivenExactRetryAfterDisplayRename()
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        var authored = scenario.Request with
        {
            Kind = " SERVICE_COMMITMENT ",
            Identifier = " native ",
            Statement = " Statement 1 ",
            Context = " Context ",
            SourceReference = " MSA "
        };
        var first = await new CreateCommitmentDraftHandler(scenario.Source.Operations(), new ProviderSource(scenario.Source.Reader, scenario.Source.Content))
            .HandleAsync(CommitmentSourceFixture.Context(authored, scenario.Author, display: "original@example.test"), CancellationToken.None);
        Assert.True(first.IsSuccess, first.Error?.Message);
        var before = await scenario.OwnerAsync();

        // Act
        var replay = await scenario.CreateDraftAsync("renamed@example.test");
        var fact = Assert.IsType<CommitmentDraftCreated>(Assert.Single(await scenario.Source.FactsAsync(scenario.Tenant, scenario.Id)));
        var after = await scenario.OwnerAsync();

        // Assert
        Assert.True(replay.IsSuccess, replay.Error?.Message);
        Assert.Equal(first.Value, replay.Value);
        Assert.Equal(before.CommittedStreamPosition, after.CommittedStreamPosition);
        Assert.Equal("original@example.test", fact.Operation.Actor.Display);
        Assert.Equal("original@example.test", fact.ActorDisplay);
        Assert.Equal(RbacIds.Member(scenario.Tenant, scenario.Author).ToString(), fact.Operation.Actor.Id);
        Assert.NotEqual(fact.Operation.Actor.Id, fact.Operation.Actor.Display);
    }

    [Fact]
    public async Task ShouldRetainVerifiedHistoryOutsideCompactOwnerGivenManyCommitmentRevisions()
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        Assert.True((await scenario.CreateDraftAsync()).IsSuccess);
        var handler = new ReviseCommitmentDraftHandler(scenario.Source.Operations());

        // Act
        for (var revision = 2; revision <= 70; revision++)
        {
            scenario.Source.Clock.Now = scenario.Source.Clock.Now.AddMinutes(1);
            var result = await handler.HandleAsync(CommitmentSourceFixture.Context(new ReviseCommitmentDraft(Uuid.CreateVersion4(),
                scenario.Tenant, scenario.Program, scenario.Id, revision - 1, $"Statement {revision}", "Context", "MSA"), scenario.Author), CancellationToken.None);
            Assert.True(result.IsSuccess, result.Error?.Message);
        }
        var owner = await scenario.OwnerAsync();
        var facts = await scenario.Source.FactsAsync(scenario.Tenant, scenario.Id);
        var original = await CommitmentFactContent.ReadChangeAsync(scenario.Source.Content,
            Assert.IsType<CommitmentDraftCreated>(facts[0]), TestContext.Current.CancellationToken);
        var current = await scenario.Source.Commitments.ReadAsync(scenario.Tenant, scenario.Program, scenario.Id,
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(70, owner.NativeSequence);
        Assert.Equal(70, owner.Revision);
        Assert.Equal("Statement 1", Assert.IsType<CommitmentDraftCreatedContent>(Assert.Single(original.Changes)).Statement);
        Assert.Equal("Statement 70", current.Draft!.Statement);
        Assert.Equal(70, current.ReadRevisions().Count);
        Assert.All(facts, fact => Assert.True(JsonSerializer.SerializeToUtf8Bytes(fact,
            ComplianceCoreJsonMetadata.Default.GetTypeInfo(fact.GetType())!).Length < 12 * 1024));
        foreach (var fact in facts)
        {
            var native = Assert.IsAssignableFrom<ICommitmentFact>(fact);
            var wrapper = await scenario.Source.Content.ReadJsonAsync<MutationResultContent>(scenario.Tenant.ToString(), native.OperationResult!,
                TestContext.Current.CancellationToken);
            var descriptor = await FirstResponses.ReplayAsync(scenario.Source.Content, scenario.Tenant.ToString(), native.FirstResponse!,
                TestContext.Current.CancellationToken);
            Assert.Equal(descriptor.ResultSchema, wrapper.Schema);
            Assert.Equal(descriptor.Body, wrapper.Value);
            Assert.Equal(200, descriptor.HttpStatus);
        }
        Assert.DoesNotContain("Statement 1", JsonSerializer.Serialize(owner.Header,
            ComplianceCoreJsonContext.Default.CommitmentAuthorityHeader), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldResolveOriginalReceiptBeforePreparationGivenUnreadableCommitmentHistory(bool unavailable)
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        Assert.True((await scenario.CreateDraftAsync()).IsSuccess);
        var request = new ReviseCommitmentDraft(Uuid.CreateVersion4(), scenario.Tenant, scenario.Program, scenario.Id, 1,
            "Statement 2", "Context", "MSA");
        var writer = new ReviseCommitmentDraftHandler(scenario.Source.Operations());
        Assert.True((await writer.HandleAsync(CommitmentSourceFixture.Context(request, scenario.Author), CancellationToken.None)).IsSuccess);
        Assert.True((await writer.HandleAsync(CommitmentSourceFixture.Context(request with
        {
            CommandId = Uuid.CreateVersion4(),
            ExpectedRevision = 2,
            Statement = "Statement 3"
        }, scenario.Author), CancellationToken.None)).IsSuccess);
        var before = await scenario.OwnerAsync();
        var missing = new UnreadableSchema(scenario.Source.Content, CommitmentFactContent.ChangeSchema, unavailable);
        var handler = new ReviseCommitmentDraftHandler(scenario.Source.Operations(missing));

        // Act
        var replay = await handler.HandleAsync(CommitmentSourceFixture.Context(request, scenario.Author), CancellationToken.None);
        var changedActor = await handler.HandleAsync(CommitmentSourceFixture.Context(request, Uuid.CreateVersion4()), CancellationToken.None);
        var changedIntent = await handler.HandleAsync(CommitmentSourceFixture.Context(request with { Statement = "Changed intent" }, scenario.Author), CancellationToken.None);
        var changedGate = await handler.HandleAsync(CommitmentSourceFixture.Context(request with { ExpectedRevision = 3 }, scenario.Author), CancellationToken.None);
        Assert.Equal(0, missing.RejectedReads);
        var fresh = await handler.HandleAsync(CommitmentSourceFixture.Context(request with
        {
            CommandId = Uuid.CreateVersion4(),
            ExpectedRevision = 3,
            Statement = "Statement 4"
        }, scenario.Author), CancellationToken.None);
        var after = await scenario.OwnerAsync();

        // Assert
        Assert.True(replay.IsSuccess, replay.Error?.Message);
        Assert.Equal(RequestErrorKind.Conflict, changedActor.Error?.Kind);
        Assert.Equal(RequestErrorKind.Conflict, changedIntent.Error?.Kind);
        Assert.Equal(RequestErrorKind.Conflict, changedGate.Error?.Kind);
        Assert.Equal(RequestErrorKind.Conflict, fresh.Error?.Kind);
        Assert.Equal(unavailable, fresh.Error!.IsTransient);
        Assert.Equal(before.CommittedStreamPosition, after.CommittedStreamPosition);
        Assert.Equal(1, missing.RejectedReads);
    }

    [Fact]
    public async Task ShouldFreezeExactWaiverAndReplayOriginalReviewGivenLaterExpiry()
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        Assert.True((await scenario.CreateDraftAsync()).IsSuccess);
        var member = RbacIds.Member(scenario.Tenant, scenario.Author);
        var scope = new SeparationOfDutiesWaiverScope(SeparationOfDutiesRecordTypes.Commitment, scenario.Id, scenario.Id, 1, SeparationOfDutiesActions.Review);
        var waiver = new SeparationOfDutiesWaiver(scenario.Tenant, Uuid.CreateVersion4());
        Assert.Null(waiver.Record(scope, member, Uuid.CreateVersion4(), "Requester", "Exact independent exception",
            scenario.Source.Clock.Now.AddMinutes(-2), scenario.Source.Clock.Now.AddHours(1)));
        Assert.Null(waiver.Approve(Uuid.CreateVersion4(), "Independent approver", scenario.Source.Clock.Now.AddMinutes(-1)));
        await scenario.Source.Writer.SaveAsync(waiver, new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);
        var request = new ReviewCommitmentDraft(Uuid.CreateVersion4(), scenario.Tenant, scenario.Program, scenario.Id, 1, "accept", "Verified",
            "Security owner", "applicable", "supported", SourceVerifiedReference: "MSA", SourceEvidence: "Signed MSA section checked",
            SeparationOfDutiesWaiverId: waiver.Id);
        var handler = new ReviewCommitmentDraftHandler(scenario.Source.Operations());
        Assert.True((await handler.HandleAsync(CommitmentSourceFixture.Context(request, scenario.Author, http: true), CancellationToken.None)).IsSuccess);
        var before = await scenario.OwnerAsync();
        scenario.Source.Clock.Now = scenario.Source.Clock.Now.AddDays(1);

        // Act
        var replay = await handler.HandleAsync(CommitmentSourceFixture.Context(request, scenario.Author, http: true), CancellationToken.None);
        var fresh = await handler.HandleAsync(CommitmentSourceFixture.Context(request with { CommandId = Uuid.CreateVersion4() },
            scenario.Author, http: true), CancellationToken.None);
        var fact = Assert.IsType<CommitmentReviewed>((await scenario.Source.FactsAsync(scenario.Tenant, scenario.Id))[^1]);
        var mutation = await CommitmentFactContent.ReadChangeAsync(scenario.Source.Content, fact,
            TestContext.Current.CancellationToken);
        var proof = Assert.Single(mutation.Waivers!);
        var after = await scenario.OwnerAsync();

        // Assert
        Assert.True(replay.IsSuccess, replay.Error?.Message);
        Assert.Equal(RequestErrorKind.Forbidden, fresh.Error?.Kind);
        Assert.Equal(before.CommittedStreamPosition, after.CommittedStreamPosition);
        Assert.Equal(waiver.Id, proof.WaiverId);
        Assert.Equal(member, proof.ActorId);
        Assert.Equal(member, proof.SubjectId);
        Assert.Equal(scope.Action, proof.Action);
        Assert.Equal(scope.RecordType, proof.TargetType);
        Assert.Equal(scope.RecordId, proof.TargetId);
        Assert.Equal(scope.VersionId, proof.TargetVersionId);
        Assert.Equal(scope.Revision, proof.TargetRevision);
        Assert.Equal(waiver.Stream, proof.ApprovalFact.Source);
        Assert.Equal(1UL, proof.ApprovalFact.ResourcePosition);
        Assert.Equal(2UL, proof.ApprovalFact.AggregateVersion);
    }

    [Theory]
    [InlineData("actor")]
    [InlineData("gate")]
    [InlineData("authority")]
    [InlineData("verified_wrong_authority")]
    public async Task ShouldRejectMalformedNativeAcceptanceGivenExactCommitmentSourceCut(string defect)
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
        if (defect == "gate")
            operation = operation with { OriginalExpectedRevision = 9 };
        var fact = Assert.IsType<CommitmentReviewed>(await CommitmentSeeds.FreezeAsync(scenario.Source.Content, rules,
            mutation, operation, 2, TestContext.Current.CancellationToken));
        var after = rules.Authority(fact.Header);
        if (defect == "actor")
            fact = fact with { ActorMemberId = RbacIds.Member(scenario.Tenant, scenario.Author) };
        if (defect == "authority")
            fact = fact with { Authority = owner.CurrentAuthority! };
        if (defect == "verified_wrong_authority")
        {
            after = after with { PendingAuthorMemberIds = [] };
            fact = fact with
            {
                Authority = await scenario.Source.Content.WriteJsonAsync(scenario.Tenant.ToString(), Uuid.CreateVersion4(),
                CommitmentFactContent.AuthoritySchema, after, TestContext.Current.CancellationToken)
            };
        }

        // Act
        var result = owner.Append(fact, owner.NativeSequence, owner.CommittedStreamPosition, mutation, before, after);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Validation, result.Error!.Kind);
        Assert.Equal(1, owner.NativeSequence);
        Assert.Single(await scenario.Source.FactsAsync(scenario.Tenant, scenario.Id));
    }

    sealed class Scenario : IAsyncDisposable
    {
        public CommitmentSourceFixture Source { get; } = new();
        public Uuid Tenant { get; } = Uuid.CreateVersion4();
        public Uuid Program { get; } = Uuid.CreateVersion4();
        public Uuid Service { get; } = Uuid.CreateVersion4();
        public Uuid Author { get; } = Uuid.CreateVersion4();
        public Uuid Id => CommitmentDraft.IdFor(Tenant, Program, "service_commitment", "NATIVE");
        public CreateCommitmentDraft Request => new(Id, Tenant, Program, Service, "service_commitment", "NATIVE", "Statement 1", "Context", "MSA");
        public static async Task<Scenario> CreateAsync()
        {
            var scenario = new Scenario();
            var service = new ProductClientServiceRules(scenario.Tenant, scenario.Service);
            Assert.True(service.Create(scenario.Program, "Service", "Purpose", "Owner", scenario.Author,
                "Author", scenario.Source.Clock.Now).IsSuccess);
            await ProductClientServiceSeeds.WriteAsync(scenario.Source.Reader, scenario.Source.Writer, scenario.Source.Events, scenario.Source.Content, service);
            return scenario;
        }
        public ValueTask<Result<CommitmentDraftRegistration>> CreateDraftAsync(string display = "author@example.test") =>
            new CreateCommitmentDraftHandler(Source.Operations(), new ProviderSource(Source.Reader, Source.Content))
                .HandleAsync(CommitmentSourceFixture.Context(Request, Author, display: display), CancellationToken.None);
        public async Task<CommitmentDraft> OwnerAsync() => await Source.Reader.HydrateAsync(new CommitmentDraft(Tenant, Id));
        public ValueTask DisposeAsync() => Source.DisposeAsync();
    }
    sealed class UnreadableSchema(IImmutableContentStore inner, string schema, bool unavailable) : IImmutableContentStore
    {
        public int RejectedReads { get; private set; }
        public Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid id, string contentSchema, string mediaType,
            ReadOnlyMemory<byte> bytes, CancellationToken ct = default) => inner.WriteVerifiedAsync(realm, id, contentSchema, mediaType, bytes, ct);
        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference, CancellationToken ct = default)
        {
            if (reference.Schema != schema)
                return inner.ReadVerifiedAsync(realm, reference, ct);
            RejectedReads++;
            throw unavailable ? new ImmutableContentUnavailableException("Commitment content is temporarily absent.")
                : new ImmutableContentIntegrityException("Commitment content digest differs.");
        }
    }
}
