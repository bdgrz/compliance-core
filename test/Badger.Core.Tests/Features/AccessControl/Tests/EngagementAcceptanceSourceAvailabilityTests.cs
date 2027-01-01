using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using static Badger.Tests.Testing.AcceptanceFacts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Retention.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.UserIdentities.Readers;
using Badger.Features.Boundaries.Readers;
namespace Badger.Tests.Features.AccessControl.Tests;

public sealed class EngagementAcceptanceSourceAvailabilityTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldPreservePendingAuthorizationGivenUnavailablePinnedSourceAndRejectCorruption(bool unavailable)
    {
        // Arrange
        await using var host = new IndependenceHost();
        var (engagement, partner) = await ReadyAsync(host);
        var request = AcceptCommand(host, engagement);
        Assert.True((await host.HttpAsync(request, partner.Actor)).IsSuccess);
        var record = await StartAsync(host, engagement, request.CommandId);
        var facts = new Dictionary<string, NativeFactReference>();
        foreach (var target in record.Targets)
            foreach (var receiver in EngagementAcceptanceProcess.Definition().Stages[0].Receivers)
            {
                if (await BuildAsync(host, record, receiver, target) is not { } command)
                    continue;
                var held = Assert.IsType<ReceiverOutcome.Applied>((await SendAsync(host, command)).Value);
                facts[ProcessRecord.FactKey(receiver, target)] = held.Fact;
            }
        record = record with { Facts = facts };
        var authorize = Assert.IsType<AuthorizeEngagementPracticeCommitments>(
            await BuildAsync(host, record, nameof(AuthorizeEngagementPracticeCommitments)));
        var services = host.Scope.ServiceProvider;
        var content = new PinnedSourceFault(host.Content, unavailable);
        var handler = new AuthorizeEngagementPracticeCommitmentsHandler(
            services.GetRequiredService<IAggregateReader>(), services.GetRequiredService<IAggregateExecutor>(),
            content, services.GetRequiredService<TimeProvider>(), services.GetRequiredService<EngagementAcceptanceVerifier>(),
            services.GetRequiredService<IPlatformUserDirectoryReader>(), services.GetRequiredService<BoundaryReader>());
        var context = new RequestContext<AuthorizeEngagementPracticeCommitments>(authorize, RequestActor.System);
        var owner = new ServiceEngagementIndependence(host.Tenant, engagement);
        var before = (await host.HydrateAsync(owner)).CommittedStreamPosition;

        // Act
        var result = await handler.HandleAsync(context, CancellationToken.None);
        var after = await host.HydrateAsync(new ServiceEngagementIndependence(host.Tenant, engagement));

        // Assert
        Assert.True(content.ReadAttempted);
        Assert.Equal(before, after.CommittedStreamPosition);
        if (unavailable)
        {
            Assert.False(result.IsSuccess);
            Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
            Assert.True(result.Error?.IsTransient);
            content.Enabled = false;
            var retried = await handler.HandleAsync(context, CancellationToken.None);
            Assert.True(retried.IsSuccess, retried.Error?.Message);
            Assert.IsType<ReceiverOutcome.Applied>(retried.Value);
        }
        else
        {
            Assert.True(result.IsSuccess, result.Error?.Message);
            Assert.IsType<ReceiverOutcome.Rejected>(result.Value);
        }
    }

    sealed class PinnedSourceFault(IImmutableContentStore inner, bool unavailable) : IImmutableContentStore
    {
        public bool Enabled { get; set; } = true;
        public bool ReadAttempted { get; private set; }
        public Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid contentId, string schema, string mediaType,
            ReadOnlyMemory<byte> bytes, CancellationToken ct = default) => inner.WriteVerifiedAsync(realm, contentId, schema, mediaType, bytes, ct);
        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference, CancellationToken ct = default)
        {
            if (!Enabled || reference.Schema is not (ProfessionalDutyContent.RecordedSchema or FirmStaffContent.StaffSchema))
                return inner.ReadVerifiedAsync(realm, reference, ct);
            ReadAttempted = true;
            return Task.FromException<ReadOnlyMemory<byte>>(unavailable
                ? new ImmutableContentUnavailableException("The exact pinned source body is not visible yet.")
                : new ImmutableContentIntegrityException("The exact pinned source body is corrupt."));
        }
    }
}
