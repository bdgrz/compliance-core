using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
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
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Applications.Commands;
using Badger.Features.Applications.Queries;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Tests.Features.Applications.Tests;

public sealed class ApplicationImportPagingTests
{
    [Fact]
    public async Task ShouldShareCursorGivenRowAndPreviewPagingAndRestartAfterLifecycleChange()
    {
        // Arrange
        await using var fixture = new ApplicationImportCompositionTests.Fixture();
        var batchId = await StageAsync(fixture, "partial", Enumerable.Range(1, 5).Select(number =>
            new ApplicationImportInputRow($"record-{number}", $"Application {number}", "Purpose", null)).ToArray());
        await fixture.CatchUpImportDirectoryAsync();

        // Act
        var rows = await fixture.Bus.SendAsync(new ListApplicationImportRows(fixture.Tenant, batchId, Limit: 2),
            fixture.Actor, TestContext.Current.CancellationToken);
        var previewWithRowsCursor = await fixture.Bus.SendAsync(new PreviewApplicationImport(fixture.Tenant, batchId,
            Limit: 2, Cursor: rows.Value!.NextCursor), fixture.Actor, TestContext.Current.CancellationToken);
        var row = (await fixture.RowsOfAsync(batchId))[0];
        Assert.True((await fixture.SendPersonalAsync(new CorrelateApplicationImportRow(Uuid.CreateVersion4(),
            fixture.Tenant, batchId, row.RowId, 1, "create_new", null, null, "Reviewed"))).IsSuccess);
        await fixture.CatchUpImportDirectoryAsync();
        var afterChange = await fixture.Bus.SendAsync(new ListApplicationImportRows(fixture.Tenant, batchId, Limit: 2,
            Cursor: rows.Value.NextCursor), fixture.Actor, TestContext.Current.CancellationToken);
        var invalid = await fixture.Bus.SendAsync(new ListApplicationImportRows(fixture.Tenant, batchId, Limit: 2,
            Cursor: "application_import_v1:garbage"), fixture.Actor, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(2, rows.Value.Items.Length);
        Assert.Equal([3, 4], previewWithRowsCursor.Value!.Items.Select(item => item.RowNumber));
        Assert.Equal(RequestErrorKind.Conflict, afterChange.Error?.Kind);
        Assert.True(afterChange.Error!.IsTransient);
        Assert.Equal(RequestErrorKind.Validation, invalid.Error?.Kind);
    }

    [Fact]
    public async Task ShouldPageAllOmissionsGivenBoundedPreviewAndRejectCursorAfterSourceAdvances()
    {
        // Arrange: five claims are published; a complete-source batch observes none of them.
        await using var fixture = new ApplicationImportCompositionTests.Fixture();
        var published = await StageAsync(fixture, "partial", Enumerable.Range(1, 5).Select(number =>
            new ApplicationImportInputRow($"claim-{number}", $"Claimed {number}", "Purpose", null)).ToArray());
        var publishedRows = await fixture.RowsOfAsync(published);
        var revision = 1L;
        foreach (var row in publishedRows)
            Assert.True((await fixture.SendPersonalAsync(new CorrelateApplicationImportRow(Uuid.CreateVersion4(),
                fixture.Tenant, published, row.RowId, revision++, "create_new", null, null, "Reviewed"))).IsSuccess);
        Assert.True((await fixture.SendPersonalAcceptedAsync(new AcceptApplicationImport(Uuid.CreateVersion4(),
            fixture.Tenant, published, revision))).IsSuccess);
        Assert.Equal(ProcessState.Completed, (await ApplicationImportProcessSupport.RunAsync(fixture.Provider,
            fixture.Provider.CreateScope().ServiceProvider, fixture.Tenant, published)).State);
        var complete = await StageAsync(fixture, "declared_complete",
            new ApplicationImportInputRow("present", "Present", "Purpose", null));
        await fixture.CatchUpImportDirectoryAsync();
        await fixture.CatchUpImportDirectoryAsync();

        // Act
        var first = await fixture.Bus.SendAsync(new PreviewMissingApplicationImportRows(fixture.Tenant, complete,
            Limit: 2), fixture.Actor, TestContext.Current.CancellationToken);
        var second = await fixture.Bus.SendAsync(new PreviewMissingApplicationImportRows(fixture.Tenant, complete,
            Limit: 2, Cursor: first.Value!.NextCursor), fixture.Actor, TestContext.Current.CancellationToken);
        var third = await fixture.Bus.SendAsync(new PreviewMissingApplicationImportRows(fixture.Tenant, complete,
            Limit: 2, Cursor: second.Value!.NextCursor), fixture.Actor, TestContext.Current.CancellationToken);
        var invalidLimit = await fixture.Bus.SendAsync(new PreviewMissingApplicationImportRows(fixture.Tenant, complete,
            Limit: 201), fixture.Actor, TestContext.Current.CancellationToken);
        var invalidCursor = await fixture.Bus.SendAsync(new PreviewMissingApplicationImportRows(fixture.Tenant,
            complete, Limit: 2, Cursor: "garbage"), fixture.Actor, TestContext.Current.CancellationToken);

        // Assert: every omission appears once in canonical order, then the cursor ends.
        var ids = first.Value.Items.Concat(second.Value.Items).Concat(third.Value!.Items)
            .Select(item => item.SourceRecordId).ToArray();
        Assert.Equal(["claim-1", "claim-2", "claim-3", "claim-4", "claim-5"], ids);
        Assert.Null(third.Value.NextCursor);
        Assert.Equal(RequestErrorKind.Validation, invalidLimit.Error?.Kind);
        Assert.False(invalidCursor.IsSuccess);
    }

    static async Task<Uuid> StageAsync(ApplicationImportCompositionTests.Fixture fixture, string coverage,
        params ApplicationImportInputRow[] rows)
    {
        var staged = await fixture.Bus.SendAsync(new StageApplicationImport(fixture.Tenant, Uuid.CreateVersion4(),
            "manual", "applications", coverage, rows), fixture.Actor);
        Assert.True(staged.IsSuccess, staged.Error?.Message);
        return staged.Value!.BatchId;
    }
}
