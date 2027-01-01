using System.Text.Json;
using Badger;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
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
using Badger.Features.MethodologyTemplates.Contracts;
using Badger.Features.MethodologyTemplates.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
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
using Badger.Features.MethodologyTemplates.Handlers;
using Badger.Features.MethodologyTemplates.Models;
using Badger.Features.MethodologyTemplates.Readers;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Programs.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Content.Persistence;
namespace Badger.Tests.Features.MethodologyTemplates.Tests;

public sealed class MethodologyTemplateNativeHistoryTests
{
    static readonly DateTimeOffset Now = new(2026, 10, 24, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ShouldRetainEveryHistoricalVersionGivenMoreThanFormerLifetimeLimit()
    {
        // Arrange
        await using var scenario = new MethodologyTemplateScenario(Now);
        var template = Uuid.CreateVersion4();
        var author = Uuid.CreateVersion4();
        Assert.True((await scenario.CreateAsync(new CreateMethodologyTemplate(template, Content("version-1"),
            "Initial"), author)).IsSuccess);

        // Act
        for (var number = 2; number <= 66; number++)
        {
            scenario.Clock.Now = Now.AddMinutes(number);
            var revised = await scenario.ReviseAsync(new ReviseMethodologyTemplateDraft(Uuid.CreateVersion4(),
                template, number - 1, Content($"version-{number}"), $"Revision {number}"), author);
            Assert.True(revised.IsSuccess, $"Version {number}: {revised.Error?.Message}");
        }
        var owner = await scenario.Reader.HydrateAsync(new MethodologyTemplate(template), TestContext.Current.CancellationToken);
        var view = await scenario.Views.ReadAsync(template, TestContext.Current.CancellationToken);
        var facts = await scenario.FactsAsync(template);

        // Assert
        Assert.Equal(66, owner.Revision);
        Assert.Equal(66, owner.VersionNumber);
        Assert.NotNull(owner.CurrentContent);
        Assert.Equal(66, view!.Versions.Count);
        Assert.Equal(Enumerable.Range(1, 66).Select(number => $"version-{number}"),
            view.Versions.Select(version => version.Content.Records[0].Summary));
        Assert.All(view.Versions.Take(65), version => Assert.Equal("superseded", version.Status));
        Assert.Equal("draft", view.Versions[^1].Status);
        foreach (var fact in facts.Cast<IMethodologyTemplateFact>())
        {
            var delta = await scenario.Content.ReadJsonAsync<MethodologyTemplateView>(MethodologyTemplate.Realm, fact.Change, ct: TestContext.Current.CancellationToken);
            Assert.Single(delta.Versions);
        }
    }

    [Fact]
    public async Task ShouldPersistBodyOutsideNativeFactsGivenAuthoredTemplateLargerThanEventFrame()
    {
        // Arrange
        await using var scenario = new MethodologyTemplateScenario(Now);
        var template = Uuid.CreateVersion4();
        var content = Content("placeholder") with
        {
            Records = Enumerable.Range(1, 80).Select(number => new MethodologyTemplateRecordContent(
                $"control-{number}", "control", $"Original control {number}", new string('x', 1200), [])).ToArray(),
        };
        Assert.True(JsonSerializer.SerializeToUtf8Bytes(content).Length > 48 * 1024);

        // Act
        var result = await scenario.CreateAsync(new CreateMethodologyTemplate(template, content,
            "Large original body"), Uuid.CreateVersion4());
        var fact = Assert.Single(await scenario.FactsAsync(template));
        var view = await scenario.Views.ReadAsync(template, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        var json = JsonSerializer.SerializeToElement(fact, fact.GetType());
        Assert.False(json.TryGetProperty("State", out _));
        Assert.DoesNotContain(new string('x', 1200), json.GetRawText());
        Assert.True(JsonSerializer.SerializeToUtf8Bytes(fact, fact.GetType()).Length < 48 * 1024);
        Assert.Equal(80, Assert.Single(view!.Versions).Content.Records.Count);
    }

    [Fact]
    public async Task ShouldReplayAllOriginalResultsGivenHistoricalBodiesUnavailableAfterRetirement()
    {
        // Arrange
        await using var scenario = new MethodologyTemplateScenario(Now);
        var template = Uuid.CreateVersion4();
        var author = Uuid.CreateVersion4();
        var reviewer = Uuid.CreateVersion4();
        var approver = Uuid.CreateVersion4();
        var create = new CreateMethodologyTemplate(template, Content("first"), "Create");
        var revise = new ReviseMethodologyTemplateDraft(Uuid.CreateVersion4(), template, 1, Content("second"), "Revise");
        var review = new ReviewMethodologyTemplate(Uuid.CreateVersion4(), template, 2, "approved", "Review");
        var publish = new ApproveMethodologyTemplateVersion(Uuid.CreateVersion4(), template, 2, "Publish");
        var retire = new RetireMethodologyTemplate(Uuid.CreateVersion4(), template, 4,
            new DateOnly(2026, 11, 1), "Retire");
        Assert.True((await scenario.CreateAsync(create, author)).IsSuccess);
        Assert.True((await scenario.ReviseAsync(revise, author)).IsSuccess);
        Assert.True((await scenario.ReviewAsync(review, reviewer)).IsSuccess);
        Assert.True((await scenario.PublishAsync(publish, approver)).IsSuccess);
        Assert.True((await new RetireMethodologyTemplateHandler(scenario.Operations()).HandleAsync(
            MethodologyTemplateScenario.Context(retire, approver), CancellationToken.None)).IsSuccess);
        var before = await scenario.Reader.HydrateAsync(new MethodologyTemplate(template), TestContext.Current.CancellationToken);
        var missing = new UnreadableSchema(scenario.Content, MethodologyTemplateReader.Schema, unavailable: true);
        await Assert.ThrowsAsync<ImmutableContentUnavailableException>(() =>
            new MethodologyTemplateReader(scenario.Reader, scenario.Events, missing).ReadAsync(template, TestContext.Current.CancellationToken).AsTask());
        scenario.Clock.Now = Now.AddDays(1);
        var operations = scenario.Operations(missing);

        // Act
        var results = new[]
        {
            await new CreateMethodologyTemplateHandler(operations).HandleAsync(
                MethodologyTemplateScenario.Context(create, author), CancellationToken.None),
            await new ReviseMethodologyTemplateDraftHandler(operations).HandleAsync(
                MethodologyTemplateScenario.Context(revise, author), CancellationToken.None),
            await new ReviewMethodologyTemplateHandler(operations).HandleAsync(
                MethodologyTemplateScenario.Context(review, reviewer), CancellationToken.None),
            await new ApproveMethodologyTemplateVersionHandler(operations).HandleAsync(
                MethodologyTemplateScenario.Context(publish, approver), CancellationToken.None),
            await new RetireMethodologyTemplateHandler(operations).HandleAsync(
                MethodologyTemplateScenario.Context(retire, approver), CancellationToken.None),
        };
        var changed = await new ReviseMethodologyTemplateDraftHandler(operations).HandleAsync(
            MethodologyTemplateScenario.Context(revise with { ExpectedRevision = 4 }, author), CancellationToken.None);
        var after = await scenario.Reader.HydrateAsync(new MethodologyTemplate(template), TestContext.Current.CancellationToken);

        // Assert
        Assert.All(results, result => Assert.True(result.IsSuccess, result.Error?.Message));
        Assert.Equal(RequestErrorKind.Conflict, changed.Error?.Kind);
        Assert.Equal(1, missing.RejectedReads);
        Assert.Equal(before.CommittedStreamPosition, after.CommittedStreamPosition);
    }

    [Theory]
    [InlineData("history", true)]
    [InlineData("history", false)]
    [InlineData("response", true)]
    [InlineData("response", false)]
    [InlineData("result", true)]
    [InlineData("result", false)]
    public async Task ShouldPreserveAuthorityAndAllowRecoveryGivenUnreadableImmutableTemplateMaterial(string stage,
        bool unavailable)
    {
        // Arrange
        await using var scenario = new MethodologyTemplateScenario(Now);
        var template = Uuid.CreateVersion4();
        var author = Uuid.CreateVersion4();
        var create = new CreateMethodologyTemplate(template, Content("first"), "Initial");
        var revise = new ReviseMethodologyTemplateDraft(Uuid.CreateVersion4(), template, 1, Content("second"), "Revise");
        Assert.True((await scenario.CreateAsync(create, author)).IsSuccess);
        var before = await scenario.Reader.HydrateAsync(new MethodologyTemplate(template), TestContext.Current.CancellationToken);
        var schema = stage switch
        {
            "history" => MethodologyTemplateReader.Schema,
            "response" => FirstResponses.Schema,
            _ => UnitResult.Schema,
        };
        var operations = scenario.Operations(new UnreadableSchema(scenario.Content, schema, unavailable));

        // Act
        var result = stage == "history"
            ? await new ReviseMethodologyTemplateDraftHandler(operations).HandleAsync(
                MethodologyTemplateScenario.Context(revise, author), CancellationToken.None)
            : await new CreateMethodologyTemplateHandler(operations).HandleAsync(
                MethodologyTemplateScenario.Context(create, author), CancellationToken.None);
        var afterFailure = await scenario.Reader.HydrateAsync(new MethodologyTemplate(template), TestContext.Current.CancellationToken);
        var recovered = stage == "history" ? await scenario.ReviseAsync(revise, author)
            : await scenario.CreateAsync(create, author);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal(unavailable, result.Error!.IsTransient);
        Assert.Equal(before.CommittedStreamPosition, afterFailure.CommittedStreamPosition);
        Assert.True(recovered.IsSuccess, recovered.Error?.Message);
    }

    [Fact]
    public async Task ShouldRetainExactPublishedPredecessorGivenSuccessorReviewAndTemplateRetirement()
    {
        // Arrange
        await using var scenario = new MethodologyTemplateScenario(Now);
        var template = Uuid.CreateVersion4();
        var author = Uuid.CreateVersion4();
        var reviewer = Uuid.CreateVersion4();
        var approver = Uuid.CreateVersion4();
        Assert.True((await scenario.CreateAsync(new CreateMethodologyTemplate(template, Content("first"),
            "Initial"), author)).IsSuccess);
        Assert.True((await scenario.ReviewAsync(new ReviewMethodologyTemplate(Uuid.CreateVersion4(), template,
            1, "approved", "Reviewed"), reviewer)).IsSuccess);
        Assert.True((await scenario.PublishAsync(new ApproveMethodologyTemplateVersion(Uuid.CreateVersion4(),
            template, 1, "Publish"), approver)).IsSuccess);
        var original = await scenario.Views.VersionAsync(template, 1, TestContext.Current.CancellationToken);
        Assert.True((await scenario.ReviseAsync(new ReviseMethodologyTemplateDraft(Uuid.CreateVersion4(), template,
            3, Content("successor"), "Revise"), author)).IsSuccess);
        Assert.True((await scenario.ReviewAsync(new ReviewMethodologyTemplate(Uuid.CreateVersion4(), template,
            2, "changes_requested", "Return successor"), reviewer)).IsSuccess);
        Assert.True((await new RetireMethodologyTemplateHandler(scenario.Operations()).HandleAsync(
            MethodologyTemplateScenario.Context(new RetireMethodologyTemplate(Uuid.CreateVersion4(), template,
                5, new DateOnly(2026, 11, 1), "Retire old platform methodology"), approver), CancellationToken.None)).IsSuccess);

        // Act
        var predecessor = await scenario.Views.VersionAsync(template, 1, TestContext.Current.CancellationToken);
        var view = await scenario.Views.ReadAsync(template, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(JsonSerializer.Serialize(original), JsonSerializer.Serialize(predecessor));
        Assert.Equal("published", predecessor!.Status);
        Assert.Equal("changes_requested", view!.Versions[^1].Status);
        Assert.Equal("retired", view.Status);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldReplayApplicationWithoutHistoryAndClassifyNewSourceReadGivenUnreadableTemplate(bool unavailable)
    {
        // Arrange
        await using var scenario = new MethodologyTemplateScenario(Now);
        var template = Uuid.CreateVersion4();
        var author = Uuid.CreateVersion4();
        var reviewer = Uuid.CreateVersion4();
        var approver = Uuid.CreateVersion4();
        var tenant = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var client = Uuid.CreateVersion4();
        var program = new ProgramRules(tenant, programId);
        Assert.Null(program.Create("SOC 2", new ProgramPlan(null, null, null, null, null, null),
            Uuid.CreateVersion4(), "Lead", Now));
        await ProgramSeeds.WriteAsync(scenario.Reader, scenario.Writer, scenario.Events, scenario.Content, program);
        Assert.True((await scenario.CreateAsync(new CreateMethodologyTemplate(template, Content("first"),
            "Initial"), author)).IsSuccess);
        Assert.True((await scenario.ReviewAsync(new ReviewMethodologyTemplate(Uuid.CreateVersion4(), template,
            1, "approved", "Reviewed"), reviewer)).IsSuccess);
        Assert.True((await scenario.PublishAsync(new ApproveMethodologyTemplateVersion(Uuid.CreateVersion4(),
            template, 1, "Publish"), approver)).IsSuccess);
        var request = new ApplyMethodologyTemplate(tenant, programId, template, 1, "annual-review");
        Assert.True((await new ApplyMethodologyTemplateHandler(scenario.ApplicationOperations(), scenario.Views).HandleAsync(MethodologyTemplateScenario.Context(request, client), CancellationToken.None)).IsSuccess);
        var applicationId = TemplateApplicationId.For(programId, template, request.ApplicationKey);
        var before = await scenario.Reader.HydrateAsync(new TemplateApplication(tenant, programId, applicationId), TestContext.Current.CancellationToken);
        var missing = new UnreadableSchema(scenario.Content, MethodologyTemplateReader.Schema, unavailable);
        var handler = new ApplyMethodologyTemplateHandler(scenario.ApplicationOperations(),
            new MethodologyTemplateReader(scenario.Reader, scenario.Events, missing));
        scenario.Clock.Now = Now.AddDays(1);

        // Act
        var replay = await handler.HandleAsync(MethodologyTemplateScenario.Context(request, client), CancellationToken.None);
        var changed = await handler.HandleAsync(MethodologyTemplateScenario.Context(request with { TemplateVersion = 2 },
            client), CancellationToken.None);
        var fresh = await handler.HandleAsync(MethodologyTemplateScenario.Context(request with { ApplicationKey = "other" },
            client), CancellationToken.None);
        var after = await scenario.Reader.HydrateAsync(new TemplateApplication(tenant, programId, applicationId), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(replay.IsSuccess, replay.Error?.Message);
        Assert.Equal(RequestErrorKind.Conflict, changed.Error?.Kind);
        Assert.Equal(RequestErrorKind.Conflict, fresh.Error?.Kind);
        Assert.Equal(unavailable, fresh.Error!.IsTransient);
        Assert.Equal(1, missing.RejectedReads);
        Assert.Equal(before.CommittedStreamPosition, after.CommittedStreamPosition);
    }

    [Fact]
    public async Task ShouldPublishMutationResultEnvelopeGivenEveryNativeTemplateCommand()
    {
        // Arrange
        await using var scenario = new MethodologyTemplateScenario(Now);
        var template = Uuid.CreateVersion4();
        var author = Uuid.CreateVersion4();
        var reviewer = Uuid.CreateVersion4();
        var approver = Uuid.CreateVersion4();
        Assert.True((await scenario.CreateAsync(new CreateMethodologyTemplate(template, Content("first"), "Create"), author)).IsSuccess);
        Assert.True((await scenario.ReviseAsync(new ReviseMethodologyTemplateDraft(Uuid.CreateVersion4(), template,
            1, Content("second"), "Revise"), author)).IsSuccess);
        Assert.True((await scenario.ReviewAsync(new ReviewMethodologyTemplate(Uuid.CreateVersion4(), template,
            2, "approved", "Review"), reviewer)).IsSuccess);
        Assert.True((await scenario.PublishAsync(new ApproveMethodologyTemplateVersion(Uuid.CreateVersion4(),
            template, 2, "Publish"), approver)).IsSuccess);
        Assert.True((await new RetireMethodologyTemplateHandler(scenario.Operations()).HandleAsync(
            MethodologyTemplateScenario.Context(new RetireMethodologyTemplate(Uuid.CreateVersion4(), template,
                4, new DateOnly(2026, 11, 1), "Retire"), approver), CancellationToken.None)).IsSuccess);

        // Act
        var facts = await scenario.FactsAsync(template);

        // Assert
        Assert.Equal(5, facts.Count);
        foreach (var fact in facts)
        {
            var native = Assert.IsAssignableFrom<IMethodologyTemplateFact>(fact);
            Assert.Equal("mutation-result-content.v1", native.OperationResult!.Schema);
            var result = await scenario.Content.ReadJsonAsync<MutationResultContent>(MethodologyTemplate.Realm, native.OperationResult, ct: TestContext.Current.CancellationToken);
            Assert.Equal(UnitResult.Schema, result.Schema);
            var body = Assert.IsType<StandardResponseBody>(result.Value);
            Assert.Equal(UnitResult.Schema, body.Content.Schema);
            _ = await scenario.Content.ReadJsonAsync<UnitResult>(MethodologyTemplate.Realm, body.Content, ct: TestContext.Current.CancellationToken);
            var json = JsonSerializer.SerializeToElement(fact,
                ComplianceCoreJsonMetadata.Default.GetTypeInfo(fact.GetType())!);
            Assert.True(json.TryGetProperty("change", out _));
            Assert.False(json.TryGetProperty("state", out _));
            Assert.False(json.TryGetProperty("content", out _));
        }
    }

    static MethodologyTemplateContent Content(string summary) => new("SOC 2 methodology",
        "Original methodology content", "soc2",
        [new MethodologyTemplateRecordContent("access-review", "control", "Review privileged access", summary, [])]);

    sealed class UnreadableSchema(IImmutableContentStore inner, string schema, bool unavailable) : IImmutableContentStore
    {
        public int RejectedReads { get; private set; }
        public Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid id, string contentSchema,
            string mediaType, ReadOnlyMemory<byte> bytes, CancellationToken ct = default) =>
            inner.WriteVerifiedAsync(realm, id, contentSchema, mediaType, bytes, ct);
        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference,
            CancellationToken ct = default)
        {
            if (reference.Schema != schema)
                return inner.ReadVerifiedAsync(realm, reference, ct);
            RejectedReads++;
            throw unavailable ? new ImmutableContentUnavailableException("The immutable template material is temporarily absent.")
                : new ImmutableContentIntegrityException("The immutable template material digest differs.");
        }
    }
}
