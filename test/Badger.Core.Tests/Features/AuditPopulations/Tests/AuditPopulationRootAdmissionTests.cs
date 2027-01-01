using System.Security.Claims;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Contracts;
using Badger.Features.AuditPopulations.History;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditPopulations.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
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
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AuditPopulations.Aggregates;
using Badger.Features.AuditPopulations.Commands;
using Badger.Features.AuditPopulations.Events;
using Badger.Features.AuditPopulations.Handlers;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Authorizers;
using Badger.Tests;
using Badger.Tests.Testing;
namespace Badger.Tests.Features.AuditPopulations.Tests;

public sealed partial class DefineAuditPopulationHandlerTests
{
    [Theory]
    [InlineData("define", true)]
    [InlineData("define", false)]
    [InlineData("generate", true)]
    [InlineData("generate", false)]
    public async Task ShouldRejectUnavailableOrCorruptSourceGivenOriginalRootRetry(string kind, bool missing)
    {
        // Arrange
        await using var fixture = new Fixture();
        var close = await fixture.SeedClosedPeriodAsync();
        var define = new DefineAuditPopulation(fixture.TenantId, fixture.ProgramId, fixture.PopulationId,
            fixture.PeriodId, close, fixture.Definition());
        var definitionContext = fixture.Context(define);
        Assert.True((await fixture.Handler().HandleAsync(definitionContext, CancellationToken.None)).IsSuccess);
        var generate = new GenerateAuditPopulation(fixture.TenantId, fixture.ProgramId, fixture.PopulationId,
            close, "source-verified-generation");
        var generationContext = new Cntryl.Portia.RequestContext<GenerateAuditPopulation>(generate,
            new RequestDispatchContext(definitionContext.Actor, new HttpInvocation("POST", "/test", "/test", "audit-root-test"), RequestMetadata.Create()));
        if (kind == "generate")
            Assert.True((await new GenerateAuditPopulationHandler(fixture.Mutations, fixture.Clock)
                .HandleAsync(generationContext, CancellationToken.None)).IsSuccess);
        var before = await fixture.Populations.ReadAsync(fixture.TenantId, fixture.ProgramId, fixture.PopulationId, TestContext.Current.CancellationToken);
        var fact = Assert.IsAssignableFrom<IAuditPopulationNativeFact>(before.Facts[^1]);
        var fault = new PopulationReadFault(fixture.PeriodContent, fact.SourceProofs, missing, null);

        // Act
        var result = kind == "define"
            ? await new DefineAuditPopulationHandler(fixture.MutationsFor(fault), fixture.Periods, fixture.Clock)
                .HandleAsync(definitionContext, CancellationToken.None)
            : await new GenerateAuditPopulationHandler(fixture.MutationsFor(fault), fixture.Clock)
                .HandleAsync(generationContext, CancellationToken.None);
        var after = await fixture.Populations.ReadAsync(fixture.TenantId, fixture.ProgramId, fixture.PopulationId, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(fault.Reads > 0);
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal(missing, result.Error?.IsTransient);
        Assert.Equal(before.Owner.CommittedStreamPosition, after.Owner.CommittedStreamPosition);
    }

    [Fact]
    public async Task ShouldCommitOneDefinitionGivenConcurrentIdenticalRequests()
    {
        // Arrange
        await using var fixture = new Fixture();
        var close = await fixture.SeedClosedPeriodAsync();
        var request = new DefineAuditPopulation(fixture.TenantId, fixture.ProgramId, fixture.PopulationId,
            fixture.PeriodId, close, fixture.Definition());
        var handler = fixture.Handler();

        // Act
        var results = await Task.WhenAll(handler.HandleAsync(fixture.Context(request), CancellationToken.None).AsTask(),
            handler.HandleAsync(fixture.Context(request), CancellationToken.None).AsTask());
        var facts = new List<DomainEvent>();
        var stream = new AuditPopulation(fixture.TenantId, fixture.ProgramId, fixture.PopulationId).Stream;
        await foreach (var record in fixture.PeriodEvents.ReadAsync(stream, 0, CancellationToken.None))
            facts.Add(record.Event);

        // Assert
        Assert.All(results, result => Assert.True(result.IsSuccess, result.Error?.Message));
        var defined = Assert.Single(facts.OfType<AuditPopulationDefinedV4>());
        await using var persistence = PersistenceTestServices.Compose();
        var serializer = persistence.GetRequiredService<IDomainEventSerializer>();
        Assert.Equal(defined, serializer.Deserialize(serializer.Serialize(defined)));
    }

    [Fact]
    public async Task ShouldReplayExistingV3DefinitionGivenReceiptBearingDefinitionSupport()
    {
        // Arrange
        await using var fixture = new Fixture();
        var close = await fixture.SeedClosedPeriodAsync();
        var request = new DefineAuditPopulation(fixture.TenantId, fixture.ProgramId, fixture.PopulationId,
            fixture.PeriodId, close, fixture.Definition());
        var context = fixture.Context(request);
        Assert.True(AuditPopulationCommandActor.TryGet(context.Actor, context.Invocation, fixture.TenantId,
            out var memberId, out var display));
        var period = await fixture.Periods.ReadAsync(fixture.TenantId, fixture.ProgramId, fixture.PeriodId, TestContext.Current.CancellationToken);
        var accepted = await fixture.Mutations.AppendUnqualifiedAsync(context, fixture.TenantId, fixture.ProgramId,
            fixture.PopulationId, rules => rules.Define(request.DefinitionId, request.Definition, period.View!,
                memberId, display, fixture.Clock.GetUtcNow()), CancellationToken.None);
        Assert.True(accepted.IsSuccess, accepted.Error?.Message);

        // Act
        var replay = await fixture.Populations.ReadAsync(fixture.TenantId, fixture.ProgramId, fixture.PopulationId, TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains(replay.Facts, fact => fact is AuditPopulationDefinedV3);
        Assert.Equal(request.DefinitionId, replay.View!.AuditPopulationDefinitionId);
    }

    [Fact]
    public async Task ShouldRejectChangedDefinitionGivenPreviouslyAcceptedDefinitionId()
    {
        // Arrange
        await using var fixture = new Fixture();
        var close = await fixture.SeedClosedPeriodAsync();
        var request = new DefineAuditPopulation(fixture.TenantId, fixture.ProgramId, fixture.PopulationId,
            fixture.PeriodId, close, fixture.Definition());
        Assert.True((await fixture.Handler().HandleAsync(fixture.Context(request), CancellationToken.None)).IsSuccess);
        var before = await fixture.Reader.HydrateAsync(new AuditPopulation(fixture.TenantId, fixture.ProgramId, fixture.PopulationId), TestContext.Current.CancellationToken);

        // Act
        var changed = request with { Definition = request.Definition with { SourceUniverse = "A different source" } };
        var result = await fixture.Handler().HandleAsync(fixture.Context(changed), CancellationToken.None);
        var after = await fixture.Reader.HydrateAsync(new AuditPopulation(fixture.TenantId, fixture.ProgramId, fixture.PopulationId), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal(before.CommittedStreamPosition, after.CommittedStreamPosition);
    }

    [Fact]
    public async Task ShouldRejectDifferentActorGivenPreviouslyAcceptedDefinitionId()
    {
        // Arrange
        await using var fixture = new Fixture();
        var close = await fixture.SeedClosedPeriodAsync();
        var request = new DefineAuditPopulation(fixture.TenantId, fixture.ProgramId, fixture.PopulationId,
            fixture.PeriodId, close, fixture.Definition());
        Assert.True((await fixture.Handler().HandleAsync(fixture.Context(request), CancellationToken.None)).IsSuccess);
        var other = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("iss", "bdgrz"), new Claim("sub", Uuid.CreateVersion4().ToString()),
                new Claim("email", "other@example.test")], "BdgrzSession"));

        // Act
        var result = await fixture.Handler().HandleAsync(fixture.Context(request, other), CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
    }

    [Fact]
    public async Task ShouldRejectDifferentResultGivenFrozenGenerationResponse()
    {
        // Arrange
        await using var fixture = new Fixture();
        var original = await NativeContent.FreezeUnitAsync(fixture.PeriodContent, fixture.TenantId, TestContext.Current.CancellationToken);
        var other = await NativeContent.FreezeUnitAsync(fixture.PeriodContent, fixture.TenantId, TestContext.Current.CancellationToken);
        var first = await FirstResponses.FreezeAsync(fixture.PeriodContent, fixture.TenantId.ToString(), original.Response, TestContext.Current.CancellationToken);
        await AuditPopulationHistory.VerifyUnitReceiptAsync(fixture.PeriodContent, fixture.TenantId,
            first, original.Result, CancellationToken.None);

        // Act
        var failure = await Record.ExceptionAsync(() => AuditPopulationHistory.VerifyUnitReceiptAsync(
            fixture.PeriodContent, fixture.TenantId, first, other.Result, CancellationToken.None));

        // Assert
        Assert.IsType<ImmutableContentIntegrityException>(failure);
    }

    [Fact]
    public async Task ShouldReplayExistingV3GenerationGivenReceiptBearingGenerationSupport()
    {
        // Arrange
        await using var fixture = new Fixture();
        var close = await fixture.SeedClosedPeriodAsync();
        var define = new DefineAuditPopulation(fixture.TenantId, fixture.ProgramId, fixture.PopulationId,
            fixture.PeriodId, close, fixture.Definition());
        var definitionContext = fixture.Context(define);
        Assert.True((await fixture.Handler().HandleAsync(definitionContext, CancellationToken.None)).IsSuccess);
        var request = new GenerateAuditPopulation(fixture.TenantId, fixture.ProgramId, fixture.PopulationId,
            close, "legacy-generation");
        var context = new Cntryl.Portia.RequestContext<GenerateAuditPopulation>(request,
            new RequestDispatchContext(definitionContext.Actor, new HttpInvocation("POST", "/test", "/test", "audit-root-test"), RequestMetadata.Create()));
        Assert.True(AuditPopulationCommandActor.TryGet(context.Actor, context.Invocation, fixture.TenantId,
            out var memberId, out var display));
        var original = await fixture.Mutations.AppendUnqualifiedAsync(context, fixture.TenantId, fixture.ProgramId,
            fixture.PopulationId, rules => rules.Generate(rules.Revision, request.GenerationKey,
                memberId, display, fixture.Clock.GetUtcNow()), CancellationToken.None);
        Assert.True(original.IsSuccess, original.Error?.Message);

        // Act
        var replay = await fixture.Populations.ReadAsync(fixture.TenantId, fixture.ProgramId, fixture.PopulationId, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("legacy-generation", replay.View!.GenerationKey);
        Assert.Contains(replay.Facts, fact => fact is AuditPopulationGeneratedV3);
    }

    [Fact]
    public async Task ShouldCommitOneGenerationGivenConcurrentIdenticalRequests()
    {
        // Arrange
        await using var fixture = new Fixture();
        var close = await fixture.SeedClosedPeriodAsync();
        var define = new DefineAuditPopulation(fixture.TenantId, fixture.ProgramId, fixture.PopulationId,
            fixture.PeriodId, close, fixture.Definition());
        var definitionContext = fixture.Context(define);
        Assert.True((await fixture.Handler().HandleAsync(definitionContext, CancellationToken.None)).IsSuccess);
        var request = new GenerateAuditPopulation(fixture.TenantId, fixture.ProgramId, fixture.PopulationId,
            close, "concurrent-generation");
        Cntryl.Portia.RequestContext<GenerateAuditPopulation> Context() => new(request,
            new RequestDispatchContext(definitionContext.Actor, new HttpInvocation("POST", "/test", "/test", "audit-root-test"), RequestMetadata.Create()));
        var handler = new GenerateAuditPopulationHandler(fixture.Mutations, fixture.Clock);

        // Act
        var results = await Task.WhenAll(handler.HandleAsync(Context(), CancellationToken.None).AsTask(),
            handler.HandleAsync(Context(), CancellationToken.None).AsTask());
        var facts = new List<DomainEvent>();
        var stream = new AuditPopulation(fixture.TenantId, fixture.ProgramId, fixture.PopulationId).Stream;
        await foreach (var record in fixture.PeriodEvents.ReadAsync(stream, 0, CancellationToken.None))
            facts.Add(record.Event);

        // Assert
        Assert.All(results, result => Assert.True(result.IsSuccess, result.Error?.Message));
        var generated = Assert.Single(facts.OfType<AuditPopulationGeneratedV4>());
        await using var persistence = PersistenceTestServices.Compose();
        var serializer = persistence.GetRequiredService<IDomainEventSerializer>();
        Assert.Equal(generated, serializer.Deserialize(serializer.Serialize(generated)));
    }

    [Fact]
    public async Task ShouldRejectDifferentActorGivenPreviouslyAcceptedGenerationKey()
    {
        // Arrange
        await using var fixture = new Fixture();
        var close = await fixture.SeedClosedPeriodAsync();
        var define = new DefineAuditPopulation(fixture.TenantId, fixture.ProgramId, fixture.PopulationId,
            fixture.PeriodId, close, fixture.Definition());
        var definitionContext = fixture.Context(define);
        Assert.True((await fixture.Handler().HandleAsync(definitionContext, CancellationToken.None)).IsSuccess);
        var request = new GenerateAuditPopulation(fixture.TenantId, fixture.ProgramId, fixture.PopulationId,
            close, "actor-bound-generation");
        Cntryl.Portia.RequestContext<GenerateAuditPopulation> Context(ClaimsPrincipal actor) => new(request,
            new RequestDispatchContext(actor, new HttpInvocation("POST", "/test", "/test", "audit-root-test"), RequestMetadata.Create()));
        var handler = new GenerateAuditPopulationHandler(fixture.Mutations, fixture.Clock);
        Assert.True((await handler.HandleAsync(Context(definitionContext.Actor), CancellationToken.None)).IsSuccess);
        var other = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("iss", "bdgrz"), new Claim("sub", Uuid.CreateVersion4().ToString()),
                new Claim("email", "other@example.test")], "BdgrzSession"));

        // Act
        var result = await handler.HandleAsync(Context(other), CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
    }

    [Fact]
    public async Task ShouldRejectChangedCloseGivenPreviouslyAcceptedGenerationKey()
    {
        // Arrange
        await using var fixture = new Fixture();
        var close = await fixture.SeedClosedPeriodAsync();
        var define = new DefineAuditPopulation(fixture.TenantId, fixture.ProgramId, fixture.PopulationId,
            fixture.PeriodId, close, fixture.Definition());
        var definitionContext = fixture.Context(define);
        Assert.True((await fixture.Handler().HandleAsync(definitionContext, CancellationToken.None)).IsSuccess);
        var request = new GenerateAuditPopulation(fixture.TenantId, fixture.ProgramId, fixture.PopulationId,
            close, "generation-key");
        Cntryl.Portia.RequestContext<GenerateAuditPopulation> Context(GenerateAuditPopulation value) => new(value,
            new RequestDispatchContext(definitionContext.Actor, new HttpInvocation("POST", "/test", "/test", "audit-root-test"), RequestMetadata.Create()));
        var handler = new GenerateAuditPopulationHandler(fixture.Mutations, fixture.Clock);
        var first = await handler.HandleAsync(Context(request), CancellationToken.None);
        Assert.True(first.IsSuccess, first.Error?.Message);
        var before = await fixture.Reader.HydrateAsync(new AuditPopulation(fixture.TenantId, fixture.ProgramId, fixture.PopulationId), TestContext.Current.CancellationToken);

        // Act
        var result = await handler.HandleAsync(Context(request with { PeriodCloseId = Uuid.CreateVersion4() }), CancellationToken.None);
        var after = await fixture.Reader.HydrateAsync(new AuditPopulation(fixture.TenantId, fixture.ProgramId, fixture.PopulationId), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal(before.CommittedStreamPosition, after.CommittedStreamPosition);
    }

    [Theory]
    [InlineData("define")]
    [InlineData("generate")]
    public async Task ShouldReplayOriginalUnitAfterClockAdvancesGivenAuditPopulationRootNativeBoundary(string kind)
    {
        // Arrange
        await using var fixture = new Fixture();
        var close = await fixture.SeedClosedPeriodAsync();
        var define = new DefineAuditPopulation(fixture.TenantId, fixture.ProgramId, fixture.PopulationId,
            fixture.PeriodId, close, fixture.Definition());
        var definitionContext = fixture.Context(define);
        var firstDefinition = await fixture.Handler().HandleAsync(definitionContext, CancellationToken.None);
        Assert.True(firstDefinition.IsSuccess, firstDefinition.Error?.Message);
        var generation = new GenerateAuditPopulation(fixture.TenantId, fixture.ProgramId, fixture.PopulationId, close, "exact-generation-key");
        var generationContext = new Cntryl.Portia.RequestContext<GenerateAuditPopulation>(generation,
            new RequestDispatchContext(definitionContext.Actor, new HttpInvocation("POST", "/test", "/test", "audit-root-test"), RequestMetadata.Create()));
        if (kind == "generate")
        {
            var generated = await new GenerateAuditPopulationHandler(fixture.Mutations, fixture.Clock).HandleAsync(generationContext, CancellationToken.None);
            Assert.True(generated.IsSuccess, generated.Error?.Message);
        }
        var before = await fixture.Reader.HydrateAsync(new AuditPopulation(fixture.TenantId, fixture.ProgramId, fixture.PopulationId), TestContext.Current.CancellationToken);
        fixture.AdvanceClock();

        // Act
        var retry = kind == "define"
            ? await fixture.Handler().HandleAsync(definitionContext, CancellationToken.None)
            : await new GenerateAuditPopulationHandler(fixture.Mutations, fixture.Clock).HandleAsync(generationContext, CancellationToken.None);
        var after = await fixture.Reader.HydrateAsync(new AuditPopulation(fixture.TenantId, fixture.ProgramId, fixture.PopulationId), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.Equal(before.Revision, after.Revision);
        Assert.Equal(before.CommittedStreamPosition, after.CommittedStreamPosition);
    }
}
