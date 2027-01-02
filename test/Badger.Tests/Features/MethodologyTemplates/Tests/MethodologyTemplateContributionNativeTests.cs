using Badger.Features.MethodologyTemplates.Commands;
using Badger.Features.MethodologyTemplates.Models;
using Badger.Tests.Testing;
using Cntryl.Portia;

namespace Badger.Tests.Features.MethodologyTemplates.Tests;

public sealed class MethodologyTemplateContributionNativeTests
{
    [Fact]
    public async Task ShouldRefuseEveryRetiredWriterWithoutFactGivenClientContribution()
    {
        // Arrange
        await using var scenario = new MethodologyTemplateContributionScenario(
            new DateTimeOffset(2026, 10, 24, 17, 0, 0, TimeSpan.Zero));
        var tenant = Uuid.CreateVersion4();
        var contribution = Uuid.CreateVersion4();
        var content = new MethodologyTemplateRecordContent("review-access", "control", "Review access",
            "Review privileged access quarterly", []);

        // Act
        var proposed = await scenario.ProposeAsync(new ProposeDeidentifiedTemplateContribution(tenant, contribution,
            Uuid.CreateVersion4(), 1, content, "Removed client identity and evidence"), Uuid.CreateVersion4());
        var reviewed = await scenario.ReviewAsync(new ReviewTemplateContribution(Uuid.CreateVersion4(), tenant,
            contribution, "approved", "Reviewed"), Uuid.CreateVersion4());
        var accepted = await scenario.AcceptAsync(new AcceptTemplateContribution(Uuid.CreateVersion4(), tenant,
            contribution, "Accepted"), Uuid.CreateVersion4());
        var facts = await scenario.FactsAsync(tenant);

        // Assert
        Assert.Equal(RequestErrorKind.Validation, proposed.Error?.Kind);
        Assert.Equal(RequestErrorKind.Validation, reviewed.Error?.Kind);
        Assert.Equal(RequestErrorKind.Validation, accepted.Error?.Kind);
        Assert.Empty(facts);
        Assert.Null(await scenario.Views.ShareAsync(tenant, contribution, TestContext.Current.CancellationToken));
    }
}
