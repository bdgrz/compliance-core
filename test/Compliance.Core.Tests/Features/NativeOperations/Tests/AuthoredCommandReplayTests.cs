using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.NativeOperations.History;
using Bdgrz.Compliance.Features.TechnologyInventory.Aggregates;
using Cntryl.Portia;

namespace Bdgrz.Compliance.Tests.Features.NativeOperations.Tests;

public sealed class AuthoredCommandReplayTests
{
    [Fact]
    public void ShouldPreserveOriginalIntentDigestGivenExplicitGeneralJsonMetadata()
    {
        // Arrange
        var owner = new Location(Uuid.CreateVersion4(), Uuid.CreateVersion4());
        var intent = new ApplicationRelationshipPaging.RelationshipCursorPayload(
            "tenant", "application", "actor", 50, 2, 3, "fingerprint");

        // Act
        var provenance = AuthoredCommandReplay.Create(owner, Uuid.CreateVersion4(), "example",
            Uuid.CreateVersion4(), 3, intent,
            CompatibilityJsonContext.Get<ApplicationRelationshipPaging.RelationshipCursorPayload>(),
            new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero));

        // Assert
        Assert.Equal("63f2b6fd267f07a36e42f2b4c51b9ef6f28d9cc6a8da5ebe27f3c19b55ef0374",
            provenance.AuthoredIntentSha256);
        Assert.Equal(owner.Stream, provenance.Owner);
        Assert.Equal(3UL, provenance.OriginalExpectedRevision);
    }
}
