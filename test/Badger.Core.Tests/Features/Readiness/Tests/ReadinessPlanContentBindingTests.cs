using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.Evidence.Models;
using Badger.Features.Readiness.Aggregates;
using Badger.Features.Readiness.Commands;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Content.Persistence;
namespace Badger.Tests.Features.Readiness.Tests;

public sealed class ReadinessPlanContentBindingTests
{
    [Theory]
    [InlineData("gap")]
    [InlineData("actor")]
    [InlineData("time")]
    [InlineData("revision")]
    public async Task ShouldRejectValidImmutablePlanBodyGivenAnotherNativeOwnerOrOriginalAttribution(string mismatch)
    {
        // Arrange
        await using var provider = ReadinessTestServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var reader = services.GetRequiredService<IAggregateReader>();
        var content = services.GetRequiredService<IImmutableContentStore>();
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var gap = Uuid.CreateVersion4();
        var command = Uuid.CreateVersion4();
        var at = DateTimeOffset.UtcNow;
        var member = Uuid.CreateVersion4();
        var actor = ActorReference.ForMember(member, "Planner");
        var plan = new ReadinessGapPlan(tenant, program, gap, command);
        var operation = ReadinessContent.Provenance(command, nameof(PlanReadinessGap), plan.Stream, actor,
            0, new string('a', 64), at);
        var view = new ReadinessGapPlanView(gap, member, DateOnly.FromDateTime(at.UtcDateTime).AddDays(30),
            "Complete original body.", actor, at)
        { Revision = 1 };
        view = mismatch switch
        {
            "gap" => view with { GapId = Uuid.CreateVersion4() },
            "actor" => view with { PlannedBy = ActorReference.ForMember(Uuid.CreateVersion4(), "Other planner") },
            "time" => view with { PlannedAt = at.AddMinutes(1) },
            "revision" => view with { Revision = 9 },
            _ => view,
        };
        var body = await ReadinessContent.WriteAsync(content, tenant, ReadinessContent.PlanSchema, view, CancellationToken.None);
        var frozen = await ReadinessContent.FreezeAsync(content, tenant, ReadinessContent.PlanViewSchema, view, CancellationToken.None);
        var first = await FirstResponses.FreezeAsync(content, tenant.ToString(), frozen.Response, TestContext.Current.CancellationToken);
        var stored = await services.GetRequiredService<IAggregateExecutor>().ExecuteAsync(plan,
            owner => AggregateOutcome.Commit(owner.Plan(operation, body, first, frozen.Result)),
            new RequestDispatchContext(RequestActor.System), CancellationToken.None);
        Assert.True(stored.IsSuccess, stored.Error?.Message);
        var owner = await reader.HydrateAsync(new ReadinessGapPlan(tenant, program, gap), TestContext.Current.CancellationToken);
        var readiness = new ReadinessReader(reader, content, services.GetRequiredService<IDomainEventReader>());

        // Act
        var failure = await Record.ExceptionAsync(async () => await readiness.ReadPlanAsync(tenant, owner, TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<ImmutableContentIntegrityException>(failure);
        Assert.Equal(view, await content.ReadJsonAsync<ReadinessGapPlanView>(tenant.ToString(), body, TestContext.Current.CancellationToken));
        Assert.Equal(1UL, owner.Version);
    }
}
