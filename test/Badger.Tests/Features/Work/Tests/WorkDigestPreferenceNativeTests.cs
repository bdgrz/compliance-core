using System.Text.Json;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.Work.Aggregates;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Queries;
namespace Badger.Tests.Features.Work.Tests;

public sealed class WorkDigestPreferenceNativeTests
{
    [Theory]
    [InlineData(false, "America/New_York")]
    [InlineData(true, "UTC")]
    public async Task ShouldReplayOriginalPreferenceWithoutAppendGivenLaterPreferenceChange(bool enabled, string zone)
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var request = Request(Uuid.CreateVersion4(), fixture.TenantId, enabled, zone);
        var original = await fixture.AsAsync(fixture.OwnerUserId, request);
        await fixture.AsAsync(fixture.OwnerUserId, Request(Uuid.CreateVersion4(), fixture.TenantId, !enabled, "Europe/London"));
        await using var scope = fixture.Provider.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var before = await reader.HydrateAsync(new WorkDigestPreference(fixture.TenantId, fixture.OwnerMemberId), TestContext.Current.CancellationToken);

        // Act
        var replay = await fixture.AsAsync(fixture.OwnerUserId, request);
        var after = await reader.HydrateAsync(new WorkDigestPreference(fixture.TenantId, fixture.OwnerMemberId), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(original, replay);
        Assert.Equal(before.CommittedStreamPosition, after.CommittedStreamPosition);
        Assert.Equal(before.Read(), after.Read());
    }

    [Fact]
    public async Task ShouldRefuseChangedAuthoredPreferenceGivenAcceptedCommandIdentity()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var id = Uuid.CreateVersion4();
        await fixture.AsAsync(fixture.OwnerUserId, Request(id, fixture.TenantId, false, "UTC"));
        await using var scope = fixture.Provider.CreateAsyncScope();

        // Act
        var changed = await scope.ServiceProvider.GetRequiredService<IRequestBus>().SendAsync(
            Request(id, fixture.TenantId, true, "UTC"), ProgramManagementServices.Actor(fixture.OwnerUserId), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(changed.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, changed.Error?.Kind);
        Assert.False((await fixture.AsAsync(fixture.OwnerUserId, new GetWorkDigestPreference(fixture.TenantId))).EmailDigestEnabled);
    }

    [Fact]
    public async Task ShouldRefuseOwnOriginalReceiptGivenCanonicalMembershipSuspended()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var request = Request(Uuid.CreateVersion4(), fixture.TenantId, false, "UTC");
        await fixture.AsAsync(fixture.OwnerUserId, request);
        await fixture.SuspendAsync(fixture.OwnerUserId);
        await using var scope = fixture.Provider.CreateAsyncScope();

        // Act
        var refused = await scope.ServiceProvider.GetRequiredService<IRequestBus>().SendAsync(request,
            ProgramManagementServices.Actor(fixture.OwnerUserId), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(refused.IsSuccess);
        Assert.Equal(RequestErrorKind.Forbidden, refused.Error?.Kind);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldClassifyUnavailableOrCorruptOriginalReceiptGivenAcceptedPreference(bool corrupt)
    {
        // Arrange
        ReceiptFault content = null!;
        var fixture = await OperationsFixture.CreateAsync(configureContent: inner => content = new ReceiptFault(inner));
        var request = Request(Uuid.CreateVersion4(), fixture.TenantId, false, "UTC");
        await fixture.AsAsync(fixture.OwnerUserId, request);
        content.Fail = true;
        content.Corrupt = corrupt;
        await using var scope = fixture.Provider.CreateAsyncScope();

        // Act
        var refused = await scope.ServiceProvider.GetRequiredService<IRequestBus>().SendAsync(request,
            ProgramManagementServices.Actor(fixture.OwnerUserId), TestContext.Current.CancellationToken);
        var current = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new WorkDigestPreference(fixture.TenantId, fixture.OwnerMemberId), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(refused.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, refused.Error?.Kind);
        Assert.Equal(!corrupt, refused.Error?.IsTransient);
        Assert.Equal(1UL, current.CommittedStreamPosition);
        Assert.False(current.Read().EmailDigestEnabled);
    }

    sealed class ReceiptFault(IImmutableContentStore inner) : IImmutableContentStore
    {
        public bool Fail { get; set; }
        public bool Corrupt { get; set; }
        public Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid id, string schema, string mediaType,
            ReadOnlyMemory<byte> bytes, CancellationToken ct = default) =>
            inner.WriteVerifiedAsync(realm, id, schema, mediaType, bytes, ct);
        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference, CancellationToken ct = default)
        {
            if (Fail && reference.Schema == FirstResponses.Schema)
                throw Corrupt ? new ImmutableContentIntegrityException("Corrupt original preference descriptor.")
                    : new ImmutableContentUnavailableException("Missing original preference descriptor.");
            return inner.ReadVerifiedAsync(realm, reference, ct);
        }
    }

    static SetWorkDigestPreference Request(Uuid id, Uuid tenant, bool enabled, string zone)
    {
        var json = $$"""{"command_id":"{{id}}","tenant_id":"{{tenant}}","email_digest_enabled":{{enabled.ToString().ToLowerInvariant()}},"time_zone_id":"{{zone}}"}""";
        return JsonSerializer.Deserialize(json, ComplianceCoreJsonContext.Default.SetWorkDigestPreference)!;
    }
}
