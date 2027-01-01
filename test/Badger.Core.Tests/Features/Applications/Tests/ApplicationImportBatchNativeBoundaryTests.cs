using System.Collections;
using System.Reflection;
using Badger.Tests.Testing;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Features.Applications.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Applications.Tests;

public sealed class ApplicationImportBatchNativeBoundaryTests
{
    [Fact]
    public async Task ShouldKeepBoundedBatchAuthorityGivenManyCorrectionsOfOneStagedRow()
    {
        // Arrange
        await using var host = new ApplicationImportHost();
        var batch = await host.StageBatchAsync();
        var row = Assert.Single(await host.RowsAsync(batch));
        for (var index = 0; index < 48; index++)
        {
            var corrected = await host.CorrelateAsync(batch.Id, row.RowId, index + 1, "create_new");
            Assert.True(corrected.IsSuccess, corrected.Error?.Message);
        }

        // Act
        var owner = await host.BatchAsync(batch.Id);
        var retained = typeof(ApplicationImportBatch).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Where(field => field.GetValue(owner) is ICollection { Count: > 1 }).ToArray();

        // Assert
        Assert.Empty(retained);
        Assert.Equal(49, owner.Revision);
        Assert.NotNull((await host.BatchHistoryAsync(owner)).GetCorrelation(row.RowId));
        Assert.Null(owner.Plan);
    }
}
