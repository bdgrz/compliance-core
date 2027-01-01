using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.UserIdentities.Readers;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Features.Exports.Commands;
using Badger.Features.UserIdentities.Aggregates;
namespace Badger.Tests.Features.UserIdentities.Tests;

public sealed class FitzEmailAddressDirectoryTests
{
    [Fact]
    public async Task ShouldListOwnAddressesGivenVerificationUpdates()
    {
        // Arrange
        var client = new InMemoryKvClient();
        var directory = new FitzEmailAddressDirectory(client);
        var owner = Uuid.CreateVersion4();
        var other = Uuid.CreateVersion4();
        var identity = new CheckpointIdentity("EmailAddressDirectory", EventStreamPattern.ForPattern("bdgrz"));
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(EmailAddressFacts.ReservedFact(owner, "first@example.com"), TestContext.Current.CancellationToken);
            await directory.ApplyAsync(EmailAddressFacts.ReservedFact(owner, "second@example.com"), TestContext.Current.CancellationToken);
            await directory.ApplyAsync(EmailAddressFacts.ReservedFact(other, "other@example.com"), TestContext.Current.CancellationToken);
            await directory.ApplyAsync(EmailAddressFacts.VerifiedFact(owner, "first@example.com", Uuid.CreateVersion4()), TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        var first = await directory.GetAsync("first@example.com", TestContext.Current.CancellationToken);

        // Act
        var page = await directory.ListAsync(owner, null, null, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(first?.Verified);
        Assert.Equal(2, page.Items.Length);
        Assert.DoesNotContain(page.Items, address => address.UserId == other);
        Assert.Contains(page.Items, address => address.EmailAddress == "second@example.com" && !address.Verified);
    }
}
