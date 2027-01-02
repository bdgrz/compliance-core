using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Retention.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Testing;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Models;
using Badger.Features.Retention.Aggregates;
using Badger.Features.Retention.Events;
using Badger.Features.Retention.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Retention.Tests;

public sealed class ArtifactDisclosureTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid ArtifactId = Uuid.CreateVersion4();
    static readonly Uuid DisclosureId = Uuid.CreateVersion4();
    static readonly ActorReference Approver = ActorReference.ForMember(Uuid.CreateVersion4(), "Compliance lead");
    static readonly ActorReference Dispatcher = ActorReference.ForMember(Uuid.CreateVersion4(), "Records owner");
    static readonly DateTimeOffset Now = new(2026, 10, 17, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ShouldRequireAvailableClassifiedArtifactGivenApproval()
    {
        // Arrange
        var disclosure = NewDisclosure();

        // Act
        var unavailable = disclosure.Request(Source() with { ArtifactState = "quarantined" },
            "External auditor", "Type I package", "Reviewed", Approver, Now);
        var unclassified = disclosure.Request(Source() with { HandlingPolicyRevision = 0 },
            "External auditor", "Type I package", "Reviewed", Approver, Now);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, Assert.IsType<RequestError>(unavailable.Error).Kind);
        Assert.Equal(RequestErrorKind.Conflict, Assert.IsType<RequestError>(unclassified.Error).Kind);
        Assert.Null(disclosure.Current);
    }

    [Fact]
    public void ShouldFenceDeliveryToApprovedPolicyVersionGivenPolicyChange()
    {
        // Arrange
        var disclosure = NewDisclosure();
        Assert.True(Approve(disclosure).IsSuccess);

        // Act
        var stalePolicy = disclosure.Deliver(Source() with { HandlingPolicyRevision = 2 }, 2,
            "delivery-001", Dispatcher, Now.AddHours(1));
        var delivered = disclosure.Deliver(Source(), 2, "delivery-001", Dispatcher,
            Now.AddHours(2));

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, Assert.IsType<RequestError>(stalePolicy.Error).Kind);
        Assert.True(delivered.IsSuccess);
        Assert.Equal("delivered", disclosure.Current!.Status);
        Assert.Equal("delivery-001", disclosure.Current.Delivery!.DeliveryReference);
        Assert.False(disclosure.Current.DownloadedCopiesRecallable);
    }

    [Fact]
    public void ShouldPreserveDeliveryAndRecordNonrecallableRevocationGivenRevoke()
    {
        // Arrange
        var disclosure = NewDisclosure();
        Assert.True(Approve(disclosure).IsSuccess);
        Assert.True(disclosure.Deliver(Source(), 2, "delivery-002", Dispatcher,
            Now.AddHours(1)).IsSuccess);

        // Act
        var stale = disclosure.Revoke(1, "Access no longer needed", Approver, Now.AddHours(2));
        var revoked = disclosure.Revoke(3, "Access no longer needed", Approver, Now.AddHours(2));
        var events = new AggregateScenario<ArtifactDisclosure>(disclosure).PendingEvents.ToArray();
        var replay = new AggregateScenario<ArtifactDisclosure>(NewDisclosure()).Given(events).Aggregate;

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, Assert.IsType<RequestError>(stale.Error).Kind);
        Assert.True(revoked.IsSuccess);
        Assert.Equal("revoked", disclosure.Current!.Status);
        Assert.Equal("delivery-002", disclosure.Current.Delivery!.DeliveryReference);
        Assert.False(disclosure.Current.DownloadedCopiesRecallable);
        Assert.Equal(disclosure.Current.Status, replay.Current!.Status);
        Assert.Equal(disclosure.Current.Delivery, replay.Current.Delivery);
    }

    [Fact]
    public void ShouldRefuseDeliveryAndRevocationWithoutFactGivenTimeBeforeApproval()
    {
        // Arrange
        var disclosure = NewDisclosure();
        Assert.True(Approve(disclosure).IsSuccess);

        // Act
        var delivered = disclosure.Deliver(Source(), 2, "delivery-early", Dispatcher, Now.AddMinutes(-1));
        var revoked = disclosure.Revoke(2, "Access no longer needed", Approver, Now.AddMinutes(-1));

        // Assert
        Assert.Equal(RequestErrorKind.Validation, Kind(delivered));
        Assert.Equal(RequestErrorKind.Validation, Kind(revoked));
        Assert.Equal("approved", disclosure.Current!.Status);
        Assert.Equal(2, PendingCount(disclosure));
    }

    [Fact]
    public void ShouldAllowOnlyExactApprovalRetryGivenDisclosureIdentity()
    {
        // Arrange
        var disclosure = NewDisclosure();
        Assert.True(disclosure.Request(Source(), "External auditor", "Type I package",
            "Approved disclosure", Approver, Now).IsSuccess);

        // Act
        var exactRetry = disclosure.Request(Source(), "External auditor", "Type I package",
            "Approved disclosure", Renamed(Approver), Now.AddMinutes(1));
        var changedRetry = disclosure.Request(Source(), "Other recipient", "Type I package",
            "Approved disclosure", Approver, Now);

        // Assert
        Assert.True(exactRetry.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, Assert.IsType<RequestError>(changedRetry.Error).Kind);
        Assert.Equal("External auditor", disclosure.Current!.Recipient);
        Assert.Single(new AggregateScenario<ArtifactDisclosure>(disclosure).PendingEvents);
    }

    [Fact]
    public void ShouldReturnOriginalApprovalGivenExactRetryAfterDeliveryAndSourceDrift()
    {
        // Arrange
        var disclosure = NewDisclosure();
        Assert.True(Approve(disclosure).IsSuccess);
        Assert.True(disclosure.Deliver(Source(), 2, "delivery-010", Dispatcher, Now.AddHours(1)).IsSuccess);

        // Act
        var retry = disclosure.Request(Source() with { ArtifactState = "quarantined", HandlingPolicyRevision = 9 },
            "External auditor", "Type I package", "Approved disclosure", Approver, Now);
        var otherArtifact = new ArtifactRetentionSource(TenantId, "evidence_artifact", Uuid.CreateVersion4(),
            new string('b', 64));
        var changedArtifact = disclosure.Request(Source() with { Source = otherArtifact },
            "External auditor", "Type I package", "Approved disclosure", Approver, Now);

        // Assert
        Assert.True(retry.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, Kind(changedArtifact));
        Assert.Equal("delivered", disclosure.Current!.Status);
        Assert.Equal(3, PendingCount(disclosure));
    }

    [Fact]
    public void ShouldAppendNothingGivenInvalidApprovalOrMissingDisclosure()
    {
        // Arrange
        var disclosure = NewDisclosure();
        var oversized = new string('r', 501);

        // Act
        var blankRecipient = disclosure.Request(Source(), " ", "Type I package", "Reviewed", Approver, Now);
        var oversizedRecipient = disclosure.Request(Source(), oversized, "Type I package", "Reviewed", Approver, Now);
        var noTimestamp = disclosure.Request(Source(), "External auditor", "Type I package", "Reviewed", Approver,
            default);
        var missingDelivery = disclosure.Deliver(Source(), 0, "delivery-011", Dispatcher, Now);
        var missingRevoke = disclosure.Revoke(0, "Not needed", Approver, Now);

        // Assert
        Assert.Equal(RequestErrorKind.Validation, Kind(blankRecipient));
        Assert.Equal(RequestErrorKind.Validation, Kind(oversizedRecipient));
        Assert.Equal(RequestErrorKind.Validation, Kind(noTimestamp));
        Assert.Equal(RequestErrorKind.NotFound, Kind(missingDelivery));
        Assert.Equal(RequestErrorKind.NotFound, Kind(missingRevoke));
        Assert.Null(disclosure.Current);
        Assert.Equal(0, PendingCount(disclosure));
    }

    [Fact]
    public void ShouldRefuseDeliveryAndAppendNothingGivenStaleRevisionOrInvalidReceipt()
    {
        // Arrange
        var disclosure = NewDisclosure();
        Assert.True(Approve(disclosure).IsSuccess);

        // Act
        var stale = disclosure.Deliver(Source(), 1, "delivery-012", Dispatcher, Now.AddHours(1));
        var blankReference = disclosure.Deliver(Source(), 2, " ", Dispatcher, Now.AddHours(1));
        var unavailable = disclosure.Deliver(Source() with { ArtifactState = "quarantined" }, 2, "delivery-012",
            Dispatcher, Now.AddHours(1));

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, Kind(stale));
        Assert.Equal(RequestErrorKind.Validation, Kind(blankReference));
        Assert.Equal(RequestErrorKind.Conflict, Kind(unavailable));
        Assert.Equal("approved", disclosure.Current!.Status);
        Assert.Equal(2, PendingCount(disclosure));
    }

    [Fact]
    public void ShouldReturnOriginalReceiptGivenExactDeliveryRetryAfterRevocationAndRefuseChangedReceipt()
    {
        // Arrange
        var disclosure = NewDisclosure();
        Assert.True(Approve(disclosure).IsSuccess);
        Assert.True(disclosure.Deliver(Source(), 2, "delivery-013", Dispatcher, Now.AddHours(1)).IsSuccess);
        Assert.True(disclosure.Revoke(3, "Access no longer needed", Approver, Now.AddHours(2)).IsSuccess);

        // Act
        var retry = disclosure.Deliver(Source() with { HandlingPolicyRevision = 7, Position = 40 }, 2,
            "delivery-013", Dispatcher, Now.AddHours(1));
        var staleRetry = disclosure.Deliver(Source(), 1, "delivery-013", Dispatcher, Now.AddHours(1));
        var changedReference = disclosure.Deliver(Source(), 2, "delivery-other", Dispatcher, Now.AddHours(1));
        var changedTime = disclosure.Deliver(Source(), 2, "delivery-013", Dispatcher, Now.AddHours(5));
        var otherMember = disclosure.ConfirmDelivery("delivery-013", Approver, Now.AddHours(1));

        // Assert
        Assert.True(retry.IsSuccess);
        Assert.True(staleRetry.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, Kind(changedReference));
        Assert.Equal(RequestErrorKind.Conflict, Kind(changedTime));
        Assert.Equal(RequestErrorKind.Conflict, Kind(otherMember));
        Assert.Equal("revoked", disclosure.Current!.Status);
        Assert.Equal(4, PendingCount(disclosure));
    }

    [Fact]
    public void ShouldRefuseDeliveryGivenRevokedUndeliveredDisclosure()
    {
        // Arrange
        var disclosure = NewDisclosure();
        Assert.True(Approve(disclosure).IsSuccess);
        Assert.True(disclosure.Revoke(2, "Recipient withdrawn", Approver, Now.AddHours(1)).IsSuccess);

        // Act
        var delivery = disclosure.Deliver(Source(), 3, "delivery-014", Dispatcher, Now.AddHours(2));
        var secondRevoke = disclosure.Revoke(3, "Different reason", Approver, Now.AddHours(3));

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, Kind(delivery));
        Assert.Equal(RequestErrorKind.Conflict, Kind(secondRevoke));
        Assert.Equal("revoked", disclosure.Current!.Status);
        Assert.Null(disclosure.Current.Delivery);
        Assert.Equal(3, PendingCount(disclosure));
    }

    [Fact]
    public void ShouldAcceptExactRevokeRetryAndRefuseChangedDecisionGivenRevokedDisclosure()
    {
        // Arrange
        var disclosure = NewDisclosure();
        Assert.True(Approve(disclosure).IsSuccess);
        Assert.True(disclosure.Revoke(2, "Recipient withdrawn", Approver, Now.AddHours(1)).IsSuccess);

        // Act
        var retry = disclosure.Revoke(2, "  Recipient withdrawn ", Renamed(Approver), Now.AddHours(4));
        var changedRationale = disclosure.Revoke(2, "Other reason", Approver, Now.AddHours(1));
        var otherMember = disclosure.Revoke(2, "Recipient withdrawn", Dispatcher, Now.AddHours(1));
        var invalid = disclosure.Revoke(2, " ", Approver, Now.AddHours(1));

        // Assert
        Assert.True(retry.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, Kind(changedRationale));
        Assert.Equal(RequestErrorKind.Conflict, Kind(otherMember));
        Assert.Equal(RequestErrorKind.Validation, Kind(invalid));
        Assert.Equal(3, PendingCount(disclosure));
    }

    [Fact]
    public void ShouldRestoreStateAndAcceptRetriesGivenValidHistoryReplay()
    {
        // Arrange
        var seed = NewDisclosure();
        Assert.True(Approve(seed).IsSuccess);
        Assert.True(seed.Deliver(Source(), 2, "delivery-015", Dispatcher, Now.AddHours(1)).IsSuccess);
        Assert.True(seed.Revoke(3, "Access no longer needed", Approver, Now.AddHours(2)).IsSuccess);
        var history = NativeFacts.Raised(seed);

        // Act
        var restored = NativeFacts.Replay(NewDisclosure(), history);
        var status = restored.Current!.Status;
        var revision = restored.Revision;
        var delivery = restored.Current.Delivery;
        var requestRetry = Request(restored);
        var deliverRetry = restored.Deliver(Source(), 2, "delivery-015", Dispatcher, Now.AddHours(1));
        var revokeRetry = restored.Revoke(3, "Access no longer needed", Approver, Now.AddHours(2));
        var changedRevoke = restored.Revoke(3, "Other reason", Approver, Now.AddHours(2));

        // Assert
        Assert.Equal(4, history.Length);
        Assert.Equal("revoked", status);
        Assert.Equal(4, revision);
        Assert.Equal("delivery-015", delivery!.DeliveryReference);
        Assert.True(requestRetry.IsSuccess);
        Assert.True(deliverRetry.IsSuccess);
        Assert.True(revokeRetry.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, Kind(changedRevoke));
        Assert.Equal(0, PendingCount(restored));
    }

    [Fact]
    public void ShouldStayUndeliverableGivenRequestWithoutArtifactRelease()
    {
        // Arrange
        var disclosure = NewDisclosure();
        Assert.True(Request(disclosure).IsSuccess);

        // Act
        var delivered = disclosure.Deliver(Source(), 1, "delivery-016", Dispatcher, Now.AddHours(1));

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, Kind(delivered));
        Assert.Equal("requested", disclosure.Current!.Status);
        Assert.Equal(1, PendingCount(disclosure));
    }

    [Fact]
    public void ShouldEndUndeliverableGivenArtifactRefusal()
    {
        // Arrange
        var disclosure = NewDisclosure();
        Assert.True(Request(disclosure).IsSuccess);

        // Act
        var refused = disclosure.RecordRefusal("Classification changed.", Now.AddMinutes(1));
        var repeat = disclosure.RecordRefusal("Classification changed.", Now.AddMinutes(2));
        var lateRelease = disclosure.ConfirmRelease(Now.AddMinutes(3));
        var delivered = disclosure.Deliver(Source(), 2, "delivery-017", Dispatcher, Now.AddHours(1));

        // Assert
        Assert.True(refused.IsSuccess);
        Assert.True(repeat.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, Kind(lateRelease));
        Assert.Equal(RequestErrorKind.Conflict, Kind(delivered));
        Assert.Equal("refused", disclosure.Current!.Status);
        var fact = Assert.IsType<ArtifactDisclosureRefused>(
            new AggregateScenario<ArtifactDisclosure>(disclosure).PendingEvents[^1]);
        Assert.Equal("Classification changed.", fact.Reason);
        Assert.Equal(2, PendingCount(disclosure));
    }

    [Fact]
    public void ShouldStayRevokedGivenReleaseArrivesAfterRevocation()
    {
        // Arrange
        var disclosure = NewDisclosure();
        Assert.True(Request(disclosure).IsSuccess);
        Assert.True(disclosure.Revoke(1, "Recipient withdrawn", Approver, Now.AddMinutes(1)).IsSuccess);

        // Act
        var released = disclosure.ConfirmRelease(Now.AddMinutes(2));

        // Assert
        Assert.True(released.IsSuccess);
        Assert.Equal("revoked", disclosure.Current!.Status);
        Assert.Equal(2, PendingCount(disclosure));
    }

    static Result Request(ArtifactDisclosure disclosure) => disclosure.Request(Source(), "External auditor",
        "Type I package", "Approved disclosure", Approver, Now);

    static Result Approve(ArtifactDisclosure disclosure)
    {
        var requested = Request(disclosure);
        return requested.IsSuccess ? disclosure.ConfirmRelease(Now) : requested;
    }

    static ActorReference Renamed(ActorReference actor) => actor with { Display = "Renamed member" };

    static RequestErrorKind Kind(Result result) => Assert.IsType<RequestError>(result.Error).Kind;

    static int PendingCount(ArtifactDisclosure disclosure) =>
        new AggregateScenario<ArtifactDisclosure>(disclosure).PendingEvents.Count;

    static ArtifactDisclosure NewDisclosure() => new(TenantId, DisclosureId);

    static ArtifactDisclosureSourceSnapshot Source() => new(
        new ArtifactRetentionSource(TenantId, "evidence_artifact", ArtifactId, new string('a', 64)),
        12, 12, 4096, "available", "restricted", 3);
}
