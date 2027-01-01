using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Services;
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
using Badger.Features.Operations.Commands;
using Badger.Features.Operations.Events;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Content.Persistence;
namespace Badger.Tests.Features.Operations.Tests;

public sealed class GenerateDueControlOccurrencesHandlerTests
{
    [Fact]
    public async Task ShouldSelectCompleteManifestAndReplayExactRetryGivenPersonalCommand()
    {
        // Arrange
        await using var fixture = new TypeIIRangeFixture();
        var (period, plan) = await StartAsync(fixture);
        var request = Request(fixture, period, "generation-001");

        // Act
        var first = await Generate(fixture, request);
        var retried = await Generate(fixture, request);
        var changed = await Generate(fixture, request with { ThroughDate = fixture.FirstEnd.AddDays(-1) });
        var selected = Assert.Single(await fixture.Host.EventsAsync<DueControlOccurrencesGenerated>(
            fixture.StreamOf(period)));
        var ids = await fixture.Host.Content.ReadJsonAsync<IReadOnlyList<Uuid>>(fixture.TenantId.ToString(),
            selected.OccurrenceIdsManifest, TestContext.Current.CancellationToken);
        var manifest = await fixture.Host.Content.ReadJsonAsync<ControlOccurrenceSelectionManifest>(
            fixture.TenantId.ToString(), selected.CreationIntentManifest, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(first.IsSuccess, first.Error?.Message);
        Assert.True(retried.IsSuccess, retried.Error?.Message);
        Assert.Equal(RequestErrorKind.Conflict, changed.Error?.Kind);
        Assert.Equal(4, ids.Count);
        Assert.Equal(ids, manifest.Selections.Select(selection => selection.OccurrenceId));
        Assert.Equal(ids.OrderBy(static id => id.ToString(), StringComparer.Ordinal), ids);
        var windows = new List<ControlCalendarWindow>();
        foreach (var selection in manifest.Selections)
        {
            var intent = await fixture.Host.Content.ReadJsonAsync<ControlOccurrenceCreationIntent>(
                fixture.TenantId.ToString(), selection.Intent, TestContext.Current.CancellationToken);
            var window = Assert.IsType<ControlCalendarWindow>(intent.Window);
            windows.Add(window);
            Assert.Equal(ControlOccurrenceIdentity.Of(fixture.TenantId, fixture.ProgramId, fixture.ControlId, window),
                intent.OccurrenceId);
            Assert.Equal(plan.PlanVersionId, intent.PlanVersionId);
            Assert.Equal(plan.Owner, intent.Owner);
            Assert.Equal(plan.ReviewerMemberId, intent.ReviewerMemberId);
            Assert.Equal(ControlOccurrenceCreationIntent.RecurringTrigger, intent.Trigger);
            Assert.Equal(selected.Operation.RootOperationId, intent.Header.RootOperationId);
        }

        Assert.Equal([new DateOnly(2026, 10, 1), new DateOnly(2027, 1, 1), new DateOnly(2027, 4, 1),
            new DateOnly(2027, 7, 1)], windows.Select(window => window.From).Order());
        Assert.Equal(2, (await fixture.PeriodAsync(period)).Revision);
    }

    [Fact]
    public async Task ShouldSelectOnlyNewlyDueOccurrencesGivenSecondGenerationKey()
    {
        // Arrange
        await using var fixture = new TypeIIRangeFixture();
        var (period, _) = await StartAsync(fixture);
        var firstQuarter = new GenerateDueControlOccurrences(fixture.TenantId, fixture.ProgramId, period,
            new DateOnly(2026, 12, 31), "generation-q1");

        // Act
        var first = await Generate(fixture, firstQuarter);
        var second = await Generate(fixture, Request(fixture, period, "generation-rest"));
        var selections = new List<int>();
        foreach (var selected in await fixture.Host.EventsAsync<DueControlOccurrencesGenerated>(fixture.StreamOf(period)))
            selections.Add((await fixture.Host.Content.ReadJsonAsync<IReadOnlyList<Uuid>>(fixture.TenantId.ToString(),
                selected.OccurrenceIdsManifest, TestContext.Current.CancellationToken)).Count);

        // Assert
        Assert.True(first.IsSuccess, first.Error?.Message);
        Assert.True(second.IsSuccess, second.Error?.Message);
        Assert.Equal([1, 3], selections);
    }

    [Fact]
    public async Task ShouldFailClosedGivenDueRecurringControlWithoutApprovedPlan()
    {
        // Arrange
        await using var fixture = new TypeIIRangeFixture();
        var period = await fixture.StartPeriodAsync();

        // Act
        var result = await Generate(fixture, Request(fixture, period, "generation-001"));

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Empty(await fixture.Host.EventsAsync<DueControlOccurrencesGenerated>(fixture.StreamOf(period)));
        Assert.Equal(1, (await fixture.PeriodAsync(period)).Revision);
    }

    [Fact]
    public async Task ShouldRejectGenerationGivenThroughDateOutsidePeriodOrMissingPeriod()
    {
        // Arrange
        await using var fixture = new TypeIIRangeFixture();
        var (period, _) = await StartAsync(fixture);

        // Act
        var outside = await Generate(fixture, Request(fixture, period, "outside") with
        {
            ThroughDate = fixture.FirstEnd.AddDays(1),
        });
        var missing = await Generate(fixture, Request(fixture, Uuid.CreateVersion4(), "missing"));

        // Assert
        Assert.Equal(RequestErrorKind.Validation, outside.Error?.Kind);
        Assert.Equal(RequestErrorKind.NotFound, missing.Error?.Kind);
        Assert.Empty(await fixture.Host.EventsAsync<DueControlOccurrencesGenerated>(fixture.StreamOf(period)));
    }

    static async Task<(Uuid Period, ControlOperatingPlanView Plan)> StartAsync(TypeIIRangeFixture fixture)
    {
        var period = await fixture.StartPeriodAsync();
        return (period, await fixture.SeedOperatingPlanAsync());
    }

    static GenerateDueControlOccurrences Request(TypeIIRangeFixture fixture, Uuid period, string key) =>
        new(fixture.TenantId, fixture.ProgramId, period, fixture.FirstEnd, key);

    static ValueTask<Result<UnitResult>> Generate(TypeIIRangeFixture fixture, GenerateDueControlOccurrences request) =>
        fixture.Host.GenerateHandler(fixture.Clock).HandleAsync(fixture.Context(request), CancellationToken.None);
}
