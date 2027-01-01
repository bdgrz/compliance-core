using Badger.Features.Workforce.Commands;
using Badger.Features.Workforce.Handlers;
using Badger.Tests.Testing;
using Cntryl.Portia;

namespace Badger.Tests.Features.Workforce.Tests;

public sealed class RetiredPersonCorrelationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRefuseRetiredCorrelationGivenLinkOrClearIntent(bool clear)
    {
        // Arrange
        var request = new CorrelatePersonMembership(Uuid.CreateVersion4(), Uuid.CreateVersion4(), Uuid.CreateVersion4(),
            1, clear ? null : Uuid.CreateVersion4());
        var context = new RequestContext<CorrelatePersonMembership>(request,
            ProgramManagementServices.Actor(Uuid.CreateVersion4()));

        // Act
        var result = await new CorrelatePersonMembershipHandler().HandleAsync(context, CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Validation, result.Error?.Kind);
        Assert.Contains("LinkPersonToMember", result.Error!.Message, StringComparison.Ordinal);
    }
}
