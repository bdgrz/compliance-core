using System.Text.Json;
using Cntryl.Portia;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Kernel.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Services;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Commands;
using Badger.Features.Tenants.Events;
using Badger.Features.Tenants.Handlers;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Tests.Testing;
namespace Badger.Tests.Features.Tenants.Tests;

public sealed class TenantMemberInvitedSerializationTests
{
    static readonly DateTimeOffset At = TenantInvitationFacts.At;

    [Fact]
    public void ShouldPreserveGuestScopeReferenceAndInvitationAttributionGivenEventRoundTrip()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var invitationId = Uuid.CreateVersion4();
        var invitation = new TenantInvitation(tenantId, invitationId);
        var invitedBy = Uuid.CreateVersion4();
        var scope = TenantInvitationFacts.Scope(TenantInvitationAdmission.GuestScopeSchema);
        var original = new TenantMemberInvited(tenantId, invitationId, "guest@example.com", "guest",
            false, new string('A', 64), At.AddDays(7), invitedBy, null, "current", scope, new DateOnly(2026, 11, 30), At,
            "Org Admin", 3, TenantInvitationFacts.Provenance(invitation, invitationId), TenantInvitationFacts.Response());
        var json = JsonSerializer.Serialize(original, ComplianceCoreJsonContext.Default.TenantMemberInvited);

        // Act
        var replayed = JsonSerializer.Deserialize(json, ComplianceCoreJsonContext.Default.TenantMemberInvited);

        // Assert
        Assert.NotNull(replayed);
        Assert.Equal(invitationId, replayed.InvitationId);
        Assert.Equal("guest", replayed.Affiliation);
        Assert.Equal(scope, replayed.GuestProgramIdsManifest);
        Assert.Equal(new DateOnly(2026, 11, 30), replayed.GuestExpiresOn);
        Assert.Equal(At, replayed.InvitedAt);
        Assert.Equal(invitedBy, replayed.InvitedBy);
        Assert.Equal("Org Admin", replayed.InvitedByDisplay);
        Assert.Equal(3, replayed.MailboxGeneration);
        Assert.Equal(original.Operation, replayed.Operation);
        Assert.Equal(original.FirstResponse, replayed.FirstResponse);
    }

    [Fact]
    public void ShouldPreserveGuestTermsGivenAcceptanceEventRoundTrip()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var invitationId = Uuid.CreateVersion4();
        var invitation = new TenantInvitation(tenantId, invitationId);
        var scope = TenantInvitationFacts.Scope(AcceptTenantInvitationHandler.GuestScopeSchema);
        var original = new TenantInvitationAccepted(tenantId, invitationId, Uuid.CreateVersion4(),
            "guest@example.com", "guest", false, null, scope, new DateOnly(2026, 11, 30), At, Uuid.CreateVersion4(),
            "Org Admin", TenantInvitationFacts.Provenance(invitation, TenantInvitationIds.AcceptanceOf(invitationId),
                "AcceptTenantInvitation"), TenantInvitationFacts.Response());
        var json = JsonSerializer.Serialize(original, ComplianceCoreJsonContext.Default.TenantInvitationAccepted);

        // Act
        var replayed = JsonSerializer.Deserialize(json, ComplianceCoreJsonContext.Default.TenantInvitationAccepted);

        // Assert
        Assert.NotNull(replayed);
        Assert.Equal(original.InvitationId, replayed.InvitationId);
        Assert.Equal("guest", replayed.Affiliation);
        Assert.Equal(scope, replayed.GuestProgramIdsManifest);
        Assert.Equal(new DateOnly(2026, 11, 30), replayed.GuestExpiresOn);
        Assert.Equal(At, replayed.AcceptedAt);
        Assert.Equal(original.InvitedBy, replayed.InvitedBy);
        Assert.Equal("Org Admin", replayed.InvitedByDisplay);
        Assert.Equal(original.Operation, replayed.Operation);
    }

    [Fact]
    public void ShouldPreserveReservedAcceptanceAndRefusalGivenEventRoundTrip()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var invitationId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var scope = TenantInvitationFacts.Scope(AcceptTenantInvitationHandler.GuestScopeSchema);
        var started = new TenantInvitationAcceptanceStarted(tenantId, invitationId, userId, At, scope);
        var refused = new TenantInvitationAcceptanceRefused(tenantId, invitationId, userId, "guest@example.com",
            TenantInvitation.MemberLiveEpisodeReason);

        // Act
        var startedBack = JsonSerializer.Deserialize(JsonSerializer.Serialize(started,
            ComplianceCoreJsonContext.Default.TenantInvitationAcceptanceStarted),
            ComplianceCoreJsonContext.Default.TenantInvitationAcceptanceStarted);
        var refusedBack = JsonSerializer.Deserialize(JsonSerializer.Serialize(refused,
            ComplianceCoreJsonContext.Default.TenantInvitationAcceptanceRefused),
            ComplianceCoreJsonContext.Default.TenantInvitationAcceptanceRefused);

        // Assert
        Assert.Equal(started, startedBack);
        Assert.Equal(refused, refusedBack);
    }

    [Fact]
    public void ShouldRoundTripMailboxFactsGivenClaimAndRelease()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var invitationId = Uuid.CreateVersion4();
        var claimed = new TenantInvitationMailboxClaimed(tenantId, "member@example.com", invitationId, 2, At);
        var released = new TenantInvitationMailboxReleased(tenantId, "member@example.com", invitationId, 2,
            TenantInvitationMailboxClaim.AcceptedReason, At.AddDays(1));

        // Act
        var claimedBack = JsonSerializer.Deserialize(JsonSerializer.Serialize(claimed,
            ComplianceCoreJsonContext.Default.TenantInvitationMailboxClaimed),
            ComplianceCoreJsonContext.Default.TenantInvitationMailboxClaimed);
        var releasedBack = JsonSerializer.Deserialize(JsonSerializer.Serialize(released,
            ComplianceCoreJsonContext.Default.TenantInvitationMailboxReleased),
            ComplianceCoreJsonContext.Default.TenantInvitationMailboxReleased);

        // Assert
        Assert.Equal(claimed, claimedBack);
        Assert.Equal(released, releasedBack);
    }

    [Fact]
    public void ShouldRoundTripDeliveryRecordGivenAttemptResults()
    {
        // Arrange
        var invitationId = Uuid.CreateVersion4();
        var attemptId = TenantInvitationDeliveryRecord.AttemptIdFor(invitationId);
        var record = TenantInvitationDeliveryRecord.Start(Uuid.CreateVersion4(), invitationId)
            .Begin(attemptId, At).WithResult(attemptId, TenantInvitationDeliveryAttempt.Rejected, "delivery_failed", At) with
        {
            Status = TenantInvitationDeliveryRecord.Failed,
            Version = 3,
        };

        // Act
        var replayed = JsonSerializer.Deserialize(JsonSerializer.Serialize(record,
            ComplianceCoreJsonContext.Default.TenantInvitationDeliveryRecord),
            ComplianceCoreJsonContext.Default.TenantInvitationDeliveryRecord);

        // Assert
        Assert.NotNull(replayed);
        Assert.Equal(record.Status, replayed.Status);
        Assert.Equal(record.Version, replayed.Version);
        Assert.Equal(record.Attempts, replayed.Attempts);
    }

    [Fact]
    public void ShouldKeepAcceptanceIdDistinctFromInvitationIdGivenDerivation()
    {
        // Arrange
        var invitationId = Uuid.CreateVersion4();

        // Act
        var acceptance = TenantInvitationIds.AcceptanceOf(invitationId);
        var request = new AcceptTenantInvitation(invitationId, Uuid.CreateVersion4(), "member@example.com", "token");

        // Assert
        Assert.NotEqual(invitationId, acceptance);
        Assert.Equal(acceptance, TenantInvitationIds.AcceptanceOf(invitationId));
        Assert.Equal(acceptance, ((IIdentifiedRequest)request).RequestId);
        Assert.NotEqual(acceptance, TenantInvitationIds.AcceptanceOf(Uuid.CreateVersion4()));
    }

    [Fact]
    public void ShouldKeepTokenOutOfTheAuthoredIntentGivenAcceptance()
    {
        // Arrange
        var invitationId = Uuid.CreateVersion4();
        var tenantId = Uuid.CreateVersion4();
        var intent = new TenantInvitationAcceptanceIntent(invitationId, tenantId, "member@example.com");

        // Act
        var digest = Badger.Features.Kernel.Services.AuthoredIntentDigest.Compute(intent);
        var changed = Badger.Features.Kernel.Services.AuthoredIntentDigest.Compute(
            intent with { EmailAddress = "other@example.com" });

        // Assert
        Assert.Equal(64, digest.Length);
        Assert.NotEqual(digest, changed);
        Assert.DoesNotContain(nameof(AcceptTenantInvitation.Token), JsonSerializer.Serialize(intent,
            ComplianceCoreJsonContext.Default.TenantInvitationAcceptanceIntent), StringComparison.OrdinalIgnoreCase);
    }
}
