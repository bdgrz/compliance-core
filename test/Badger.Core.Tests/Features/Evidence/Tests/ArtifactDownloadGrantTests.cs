using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Evidence.Events;
using Badger.Tests.Testing;
namespace Badger.Tests.Features.Evidence.Tests;

public sealed class ArtifactDownloadGrantTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid ArtifactId = Uuid.CreateVersion4();
    static readonly Uuid RequestId = Uuid.CreateVersion4();
    static readonly string Sha256 = new('a', 64);
    static readonly ActorReference Actor = ActorReference.ForMember(Uuid.CreateVersion4(), "Member");
    static readonly DateTimeOffset Now = new(2026, 10, 27, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ShouldDeriveGrantIdentityGivenArtifactTenantAndRequest()
    {
        // Arrange
        var expected = Uuid.CreateVersion5(ArtifactId,
            $"artifact-download-grant:v1:{TenantId}:{RequestId}");

        // Act
        var grant = NewGrant();

        // Assert
        Assert.Equal(expected, grant.Id);
        Assert.Equal(TenantId.ToString(), grant.Stream.Realm);
        Assert.Equal(ArtifactDownloadGrant.Area, grant.Stream.Area);
    }

    [Fact]
    public void ShouldRecordAttributedReceiptGivenDownload()
    {
        // Arrange
        var grant = NewGrant();

        // Act
        var issued = grant.Issue(4, Sha256, 10, " Review evidence ", Actor, Now);

        // Assert
        Assert.True(issued.IsSuccess, issued.Error?.Message);
        var fact = Assert.IsType<EvidenceArtifactDownloadIssued>(
            Assert.Single(new AggregateScenario<ArtifactDownloadGrant>(grant).PendingEvents));
        Assert.Equal(ArtifactId, fact.ArtifactId);
        Assert.Equal(RequestId, fact.RequestId);
        Assert.Equal(4, fact.Revision);
        Assert.Equal("Review evidence", fact.Purpose);
        Assert.Equal(Actor, fact.IssuedBy);
    }

    [Fact]
    public void ShouldConfirmRetryAndRefuseChangedIntentGivenReplayedReceipt()
    {
        // Arrange
        var source = NewGrant();
        Assert.True(source.Issue(4, Sha256, 10, "Review evidence", Actor, Now).IsSuccess);
        var grant = NativeFacts.Replay(NewGrant(), NativeFacts.Raised(source));

        // Act
        var retry = grant.Issue(5, Sha256, 10, "Review evidence", Actor with { Display = "Renamed" },
            Now.AddMinutes(1));
        var changedPurpose = grant.Issue(4, Sha256, 10, "Different purpose", Actor, Now);
        var otherMember = grant.Issue(4, Sha256, 10, "Review evidence",
            ActorReference.ForMember(Uuid.CreateVersion4(), "Member"), Now);

        // Assert
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.Equal(RequestErrorKind.Conflict, changedPurpose.Error?.Kind);
        Assert.Equal(RequestErrorKind.Conflict, otherMember.Error?.Kind);
        Assert.Empty(new AggregateScenario<ArtifactDownloadGrant>(grant).PendingEvents);
    }

    [Fact]
    public void ShouldAppendNothingGivenInvalidDownload()
    {
        // Arrange
        var grant = NewGrant();

        // Act
        var badHash = grant.Issue(4, "ABC", 10, "Review evidence", Actor, Now);
        var emptyLength = grant.Issue(4, Sha256, 0, "Review evidence", Actor, Now);
        var blankPurpose = grant.Issue(4, Sha256, 10, " ", Actor, Now);
        var system = grant.Issue(4, Sha256, 10, "Review evidence",
            ActorReference.ForSystemProcess("exporter", "Exporter"), Now);

        // Assert
        Assert.Equal(RequestErrorKind.Validation, badHash.Error?.Kind);
        Assert.Equal(RequestErrorKind.Validation, emptyLength.Error?.Kind);
        Assert.Equal(RequestErrorKind.Validation, blankPurpose.Error?.Kind);
        Assert.Equal(RequestErrorKind.Validation, system.Error?.Kind);
        Assert.Empty(new AggregateScenario<ArtifactDownloadGrant>(grant).PendingEvents);
    }

    static ArtifactDownloadGrant NewGrant() => new(TenantId, ArtifactId, RequestId);
}
