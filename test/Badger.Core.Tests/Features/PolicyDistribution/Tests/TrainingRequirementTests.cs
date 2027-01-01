using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Security.Claims;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Fitz;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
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
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Policies.Rules;
using Badger.Features.PolicyDistribution.History;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.PolicyDistribution.Readers;
using Badger.Features.PolicyDistribution.Rules;
using Badger.Features.PolicyDistribution.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Rules;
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
using Badger.Tests.Features.Controls.Tests;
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
using Badger.Features.PolicyDistribution.Aggregates;
using Badger.Features.PolicyDistribution.Commands;
using Badger.Features.PolicyDistribution.Handlers;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceUse.Handlers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Tests.Features.PolicyDistribution.Tests;

[Trait("Category", "CassieIntegration")]
[Collection("Cassie test server")]
[Trait("Category", "CassieIntegration")]
public sealed class TrainingRequirementTests
{
    static readonly Uuid Tenant = Uuid.Parse("11111111-1111-4111-8111-111111111111", CultureInfo.InvariantCulture);
    static readonly Uuid Program = Uuid.Parse("22222222-2222-4222-8222-222222222222", CultureInfo.InvariantCulture);

    static readonly TrainingRequirementContent Content = new("Security Awareness", "Annual course",
        PolicyAudience.CoreSecurity, null, "manual");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldReturnPendingOnlyForMissingContentGivenTrainingRequirementQuery(bool unavailable)
    {
        // Arrange
        await using var host = await CampaignHost.CreateAsync();
        await host.SeedAsync();
        var id = await TrainingSeed.DefineAsync(host.Provider, host.Tenant, host.Program, "TR-SEC", Content,
            host.ManagerActor, host.Clock.GetUtcNow());
        var owner = await ProgramManagementServices.HydrateAsync(host.Provider, new TrainingRequirement(host.Tenant, id));
        var store = new FaultedContent(host.Content, owner.Latest!.ContentContent.ContentId, unavailable);
        var handler = new GetTrainingRequirementHandler(host.Scope.ServiceProvider.GetRequiredService<IAggregateReader>(), host.Events, store);
        var context = new InventoryRequestContext<GetTrainingRequirement>(new GetTrainingRequirement(host.Tenant,
            host.Program, id), new ClaimsPrincipal());

        // Act
        var result = await handler.HandleAsync(context, CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error!.Kind);
        Assert.Equal(unavailable, result.Error.IsTransient);
    }

    [Fact]
    public async Task ShouldKeepRequirementAuthorityBoundedGivenManyNativeVersions()
    {
        // Arrange
        await using var host = await CampaignHost.CreateAsync();
        await host.SeedAsync();
        var id = TrainingRequirementIdentity.IdFor(host.Tenant, host.Program, "TR-SEC");
        var defined = await host.SendAsync(new DefineTrainingRequirement(id, host.Tenant, host.Program, "TR-SEC", Content),
            host.Manager);
        Assert.True(defined.IsSuccess, defined.Error?.Message);
        for (var version = 1; version < 32; version++)
        {
            var revised = await host.SendAsync(new ReviseTrainingRequirement(Uuid.CreateVersion4(), host.Tenant,
                host.Program, id, version, Content with { CourseName = $"Course version {version + 1}" }), host.Manager);
            Assert.True(revised.IsSuccess, revised.Error?.Message);
        }

        // Act
        var requirement = await ProgramManagementServices.HydrateAsync(host.Provider,
            new TrainingRequirement(host.Tenant, id));
        var pinned = await host.SendAsync(new GetTrainingRequirement(host.Tenant, host.Program, id, 1), host.Manager);

        // Assert
        Assert.Equal(32, requirement.CurrentVersion);
        Assert.True(pinned.IsSuccess, pinned.Error?.Message);
        Assert.Equal("Security Awareness", pinned.Value.Content.CourseName);
        Assert.Equal(32, pinned.Value.LatestVersion);
        Assert.All(typeof(TrainingRequirement).GetFields(
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly), field =>
            Assert.False(field.GetValue(requirement) is ICollection { Count: > 2 },
                $"The requirement command owner retains lifetime version history in {field.Name}."));
    }

    [Theory]
    [InlineData("TR-SEC", "7d484654-8238-5ea8-a5bf-69a4931b7349")]
    [InlineData("  tr-sec ", "7d484654-8238-5ea8-a5bf-69a4931b7349")]
    [InlineData("SAT_2026.1", "f44215ec-6f52-5bb3-a3cc-3933706d7cbd")]
    [InlineData("a", "fc063986-e089-5051-be41-6e0c7134d35c")]
    public void ShouldKeepPublishedIdentityVectorsGivenNormalizedIdentifier(string identifier, string expected)
    {
        // Arrange

        // Act
        var id = TrainingRequirementIdentity.IdFor(Tenant, Program, identifier);

        // Assert
        Assert.Equal(Uuid.Parse(expected, CultureInfo.InvariantCulture), id);
    }

    [Fact]
    public void ShouldKeepIdentityIndependentGivenDifferentIdentifiersProgramsOrTenants()
    {
        // Arrange
        var other = Uuid.CreateVersion4();

        // Act
        var ids = new[]
        {
            TrainingRequirementIdentity.IdFor(Tenant, Program, "TR-A"),
            TrainingRequirementIdentity.IdFor(Tenant, Program, "TR-B"),
            TrainingRequirementIdentity.IdFor(Tenant, other, "TR-A"),
            TrainingRequirementIdentity.IdFor(other, Program, "TR-A"),
        };

        // Assert
        Assert.Equal(ids.Length, ids.Distinct().Count());
    }

    [Theory]
    [InlineData("TR-SEC", true)]
    [InlineData("TR_SEC.2026", true)]
    [InlineData("", false)]
    [InlineData("TR SEC", false)]
    [InlineData("TR/SEC", false)]
    public void ShouldAcceptOnlyAsciiLettersDigitsAndSeparatorsGivenIdentifier(string identifier, bool valid)
    {
        // Arrange

        // Act
        var result = TrainingRequirementIdentity.IsValidIdentifier(
            TrainingRequirementIdentity.NormalizeIdentifier(identifier));

        // Assert
        Assert.Equal(valid, result);
    }

    [Fact]
    public async Task ShouldRegisterFirstVersionAndReplayOriginalRegistrationGivenExactRetryAfterRevision()
    {
        // Arrange
        await using var host = await CampaignHost.CreateAsync();
        await host.SeedAsync();
        var id = TrainingRequirementIdentity.IdFor(host.Tenant, host.Program, "TR-SEC");
        var define = new DefineTrainingRequirement(id, host.Tenant, host.Program, "tr-sec", Content);
        var defined = await host.SendAsync(define, host.Manager);
        var revise = new ReviseTrainingRequirement(Uuid.CreateVersion4(), host.Tenant, host.Program, id, 1,
            Content with { CourseName = "Security Awareness v2" });
        var revised = await host.SendAsync(revise, host.Manager);

        // Act
        var retry = await host.SendAsync(define, host.Manager);
        var revisedAgain = await host.SendAsync(revise, host.Manager);
        var changed = await host.SendAsync(define with { Content = Content with { Description = "Changed" } },
            host.Manager);

        // Assert
        Assert.True(defined.IsSuccess, defined.Error?.Message);
        Assert.Equal(new TrainingRequirementRegistration(id, "TR-SEC", 1), defined.Value);
        Assert.Equal(new TrainingRequirementRegistration(id, "TR-SEC", 2), revised.Value);
        Assert.Equal(defined.Value, retry.Value);
        Assert.Equal(revised.Value, revisedAgain.Value);
        Assert.Equal(RequestErrorKind.Conflict, changed.Error?.Kind);
        await using var scope = host.Provider.CreateAsyncScope();
        var requirement = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new TrainingRequirement(host.Tenant, id), TestContext.Current.CancellationToken);
        Assert.Equal(2, requirement.CurrentVersion);
        Assert.Equal(2, (await TrainingRequirementHistory.FactsAsync(
            scope.ServiceProvider.GetRequiredService<IDomainEventReader>(), requirement, TestContext.Current.CancellationToken)).Count);
        Assert.Equal("TR-SEC", requirement.Identifier);
    }

    [Fact]
    public async Task ShouldRejectWithoutAppendGivenMismatchedIdentityOrInvalidContent()
    {
        // Arrange
        await using var host = await CampaignHost.CreateAsync();
        await host.SeedAsync();
        var id = TrainingRequirementIdentity.IdFor(host.Tenant, host.Program, "TR-SEC");

        // Act
        var wrongId = await host.SendAsync(new DefineTrainingRequirement(Uuid.CreateVersion4(), host.Tenant,
            host.Program, "TR-SEC", Content), host.Manager);
        var badIdentifier = await host.SendAsync(new DefineTrainingRequirement(id, host.Tenant, host.Program,
            "TR SEC", Content), host.Manager);
        var badSource = await host.SendAsync(new DefineTrainingRequirement(id, host.Tenant, host.Program, "TR-SEC",
            Content with { DeliverySource = "connector" }), host.Manager);
        var noCourse = await host.SendAsync(new DefineTrainingRequirement(id, host.Tenant, host.Program, "TR-SEC",
            Content with { CourseName = " " }), host.Manager);
        var badAudience = await host.SendAsync(new DefineTrainingRequirement(id, host.Tenant, host.Program, "TR-SEC",
            Content with { AudienceKind = "everyone_ever" }), host.Manager);

        // Assert
        foreach (var result in new[] { wrongId, badIdentifier, badSource, noCourse, badAudience })
            Assert.Equal(RequestErrorKind.Validation, result.Error?.Kind);
        await using var scope = host.Provider.CreateAsyncScope();
        var requirement = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new TrainingRequirement(host.Tenant, id), TestContext.Current.CancellationToken);
        Assert.False(requirement.IsDefined);
    }

    [Theory]
    [InlineData("TR-OTHER", true)]
    [InlineData("TR-SEC", false)]
    [InlineData("tr-sec", true)]
    [InlineData("TR SEC", true)]
    public async Task ShouldRefuseDefinitionWithoutFactGivenIdentifierNotMatchingRequirementId(string identifier,
        bool sameProgram)
    {
        // Arrange
        await using var host = await CampaignHost.CreateAsync();
        await host.SeedAsync();
        var id = TrainingRequirementIdentity.IdFor(host.Tenant, host.Program, "TR-SEC");
        var program = sameProgram ? host.Program : Uuid.CreateVersion4();
        var requirement = new TrainingRequirement(host.Tenant, id);
        var store = host.Scope.ServiceProvider.GetRequiredService<IImmutableContentStore>();
        var contentRef = await TrainingRequirementRules.WriteContentAsync(store, host.Tenant, Content,
            CancellationToken.None);
        var provenance = PolicyCampaignContent.Provenance(id, "DefineTrainingRequirement", requirement.Stream,
            requirement.Stream, host.ManagerActor, null, new string('2', 64), host.Clock.GetUtcNow());

        // Act
        var result = requirement.Define(provenance, program, identifier, contentRef,
            TrainingRequirementRules.Hash(Content), host.ManagerActor, host.Clock.GetUtcNow(), contentRef,
            contentRef);

        // Assert
        Assert.Equal(RequestErrorKind.Validation, result.Error?.Kind);
        Assert.False(requirement.IsDefined);
    }

    [Fact]
    public async Task ShouldRejectStaleVersionAndKeepSoleVersionCounterGivenRevisions()
    {
        // Arrange
        await using var host = await CampaignHost.CreateAsync();
        await host.SeedAsync();
        var id = TrainingRequirementIdentity.IdFor(host.Tenant, host.Program, "TR-SEC");
        await host.SendAsync(new DefineTrainingRequirement(id, host.Tenant, host.Program, "TR-SEC", Content),
            host.Manager);

        // Act
        var stale = await host.SendAsync(new ReviseTrainingRequirement(Uuid.CreateVersion4(), host.Tenant,
            host.Program, id, 0, Content with { CourseName = "Stale" }), host.Manager);
        var missing = await host.SendAsync(new ReviseTrainingRequirement(Uuid.CreateVersion4(), host.Tenant,
            host.Program, Uuid.CreateVersion4(), 1, Content), host.Manager);
        var other = await host.SendAsync(new ReviseTrainingRequirement(Uuid.CreateVersion4(), host.Tenant,
            Uuid.CreateVersion4(), id, 1, Content), host.Manager);
        var invalid = await host.SendAsync(new ReviseTrainingRequirement(Uuid.CreateVersion4(), host.Tenant,
            host.Program, id, 1, Content with { DeliverySource = "connector" }), host.Manager);
        var next = await host.SendAsync(new ReviseTrainingRequirement(Uuid.CreateVersion4(), host.Tenant, host.Program,
            id, 1, Content with { CourseName = "v2" }), host.Manager);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, stale.Error?.Kind);
        Assert.Equal(RequestErrorKind.NotFound, missing.Error?.Kind);
        Assert.Equal(RequestErrorKind.NotFound, other.Error?.Kind);
        Assert.Equal(RequestErrorKind.Validation, invalid.Error?.Kind);
        Assert.Equal(2, next.Value.Version);
    }

    [Fact]
    public async Task ShouldNotConflictGivenConcurrentDefinitionsOfDifferentRequirements()
    {
        // Arrange
        await using var host = await CampaignHost.CreateAsync();
        await host.SeedAsync();
        var identifiers = Enumerable.Range(0, 8).Select(index => $"TR-{index}").ToArray();

        // Act
        var results = await Task.WhenAll(identifiers.Select(identifier => host.SendAsync(
            new DefineTrainingRequirement(TrainingRequirementIdentity.IdFor(host.Tenant, host.Program, identifier),
                host.Tenant, host.Program, identifier, Content), host.Manager)));

        // Assert
        Assert.All(results, result => Assert.True(result.IsSuccess, result.Error?.Message));
        Assert.Equal(identifiers.Length, results.Select(result => result.Value.RequirementId).Distinct().Count());
    }

    [Fact]
    public async Task ShouldKeepLaunchedMaterialGivenLaterRequirementRevision()
    {
        // Arrange
        await using var harness = new CampaignOwnerHarness();
        var id = await TrainingSeed.DefineAsync(harness.Provider, harness.TenantId, harness.ProgramId, "TR-SEC",
            Content, harness.Manager, CampaignOwnerHarness.Now);
        var first = TrainingRequirementRules.Clean(Content);
        var subject = new CampaignSubject("training", id, "TR-SEC", first.CourseName, 1,
            TrainingRequirementRules.Hash(first));
        var person = Uuid.CreateVersion4();
        var campaignId = Uuid.CreateVersion4();
        await CampaignSeed.LaunchAsync(harness.Provider, harness.TenantId, harness.ProgramId, campaignId, subject,
            PolicyAudience.CoreSecurity, [], Uuid.CreateVersion4(), new string('b', 64), new RosterAudience(
                new Dictionary<Uuid, RosterMatch> { [person] = new(person, "Ada", "employee", null, new DateOnly(2025, 1, 1)) },
                new HashSet<Uuid> { person }), new DateOnly(2026, 12, 1), null, harness.Manager, harness.ManagerId,
            CampaignOwnerHarness.Now);

        // Act
        await TrainingSeed.ReviseAsync(harness.Provider, harness.TenantId, id, "TR-SEC", 1,
            Content with { CourseName = "Changed" }, harness.Manager, CampaignOwnerHarness.Now.AddDays(1));
        var state = await harness.StateAsync(campaignId);
        await using var scope = harness.Provider.CreateAsyncScope();
        var requirement = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new TrainingRequirement(harness.TenantId, id), TestContext.Current.CancellationToken);
        var pinned = await TrainingRequirementRules.ViewAsync(
            scope.ServiceProvider.GetRequiredService<IImmutableContentStore>(),
            scope.ServiceProvider.GetRequiredService<IDomainEventReader>(), requirement, 1, CancellationToken.None);

        // Assert
        Assert.Equal(subject.ContentSha256, state.Campaign.Subject!.ContentSha256);
        Assert.Equal(1, state.Campaign.Subject.Version);
        Assert.Equal(subject.ContentSha256, pinned!.ContentSha256);
        Assert.Equal("Security Awareness", pinned.Content.CourseName);
        Assert.Equal(2, pinned.LatestVersion);
    }

    [Fact]
    public async Task ShouldProjectLatestVersionsOrderedByIdentifierGivenCatalogProjection()
    {
        // Arrange
        await using var harness = new CampaignOwnerHarness();
        var ids = new List<Uuid>();
        foreach (var identifier in new[] { "TR-B", "TR-A", "TR-C" })
            ids.Add(await TrainingSeed.DefineAsync(harness.Provider, harness.TenantId, harness.ProgramId, identifier,
                Content, harness.Manager, CampaignOwnerHarness.Now));
        await TrainingSeed.ReviseAsync(harness.Provider, harness.TenantId, ids[0], "TR-B", 1,
            Content with { CourseName = "B v2" }, harness.Manager, CampaignOwnerHarness.Now.AddDays(1));
        var directory = new FitzTrainingRequirementDirectory(new InMemoryKvClient(),
            harness.Provider.GetRequiredService<IImmutableContentStore>());
        var pattern = EventStreamPattern.ForPattern(harness.TenantId.ToString(), TrainingRequirement.Area);
        var identity = new CheckpointIdentity(FitzTrainingRequirementDirectory.ProjectorName, pattern);

        // Act
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(identity,
                         ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            var cursor = EventCursor.Start;
            await foreach (var record in harness.Events.ReadAsync(pattern, cursor, CancellationToken.None))
            {
                await directory.ApplyAsync(record.Event, TestContext.Current.CancellationToken);
                cursor = record.NextCursor;
            }

            await batch.CommitAsync(new ProjectionCheckpoint(cursor), TestContext.Current.CancellationToken);
        }

        var page = await directory.ListProgramAsync(harness.TenantId, harness.ProgramId, 50, null, TestContext.Current.CancellationToken);
        var otherProgram = await directory.ListProgramAsync(harness.TenantId, Uuid.CreateVersion4(), 50, null, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(["TR-A", "TR-B", "TR-C"], page.Items.Select(static item => item.Identifier));
        var changed = page.Items.Single(static item => item.Identifier == "TR-B");
        Assert.Equal("B v2", changed.Content.CourseName);
        Assert.Equal(2, changed.Version);
        Assert.Equal(2, changed.LatestVersion);
        Assert.Empty(otherProgram.Items);
    }

    sealed class FaultedContent(IImmutableContentStore inner, Uuid selected, bool unavailable) : IImmutableContentStore
    {
        public Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid contentId, string schema, string mediaType,
            ReadOnlyMemory<byte> bytes, CancellationToken ct = default) =>
            inner.WriteVerifiedAsync(realm, contentId, schema, mediaType, bytes, ct);

        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference,
            CancellationToken ct = default) => reference.ContentId != selected
            ? inner.ReadVerifiedAsync(realm, reference, ct)
            : throw (unavailable
                ? new ImmutableContentUnavailableException("Selected source has not become visible.")
                : new ImmutableContentIntegrityException("Selected source is corrupt."));
    }
}
