using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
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
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Applications.Commands;
using Badger.Features.Applications.Events;
using Badger.Features.Processes.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Applications.Tests;

public sealed class ApplicationImportCommitSourceBindingTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRejectChangedNativeSourceTupleGivenAcceptedImportPublication(bool changePosition)
    {
        // Arrange
        await using var host = new ApplicationImportHost();
        var command = Assert.IsType<CommitApplicationImportBatch>(await ApplicationImportTargetPreparationTests.SeedAsync(host, "commit"));
        var first = await host.SendAsync(command);
        Assert.True(first.IsSuccess, first.Error?.Message);
        var changed = command with
        {
            Source = changePosition
                ? command.Source with { AggregateVersion = command.Source.AggregateVersion + 1 }
                : command.Source with { EventId = Uuid.CreateVersion4() },
        };

        // Act
        var refused = await host.SendAsync(changed);

        // Assert
        Assert.False(refused.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, refused.Error?.Kind);
        Assert.Single(await host.EventsAsync<ApplicationImportCommitted>(command.Target));
        Assert.IsType<ReceiverOutcome.Applied>(first.Value);
    }
}
