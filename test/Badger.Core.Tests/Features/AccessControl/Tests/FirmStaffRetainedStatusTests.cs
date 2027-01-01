using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.History;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessReviews.Tests;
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
using Badger.Tests.Features.Exports.Tests;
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
using Badger;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Models;
using Badger.Features.Incidents.Commands;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.AccessControl.Tests;

public sealed class FirmStaffRetainedStatusTests
{
    [Fact]
    public async Task ShouldVerifyOriginalStatusGivenLaterStaffChanges()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddCompliance(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
            ["Fitz:ApplicationName"] = "compliance",
            ["Cassie:ConnectionString"] = "Host=127.0.0.1;Port=1;Database=postgres;Username=root;Password=test",
        }).Build(), developerAuthentication: true);
        var events = new InMemoryEventStore();
        services.AddSingleton<IEventStore>(events);
        services.AddSingleton<IDomainEventReader>(events);
        services.AddSingleton<IKvClient>(new InMemoryKvClient());
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        var staffId = Uuid.CreateVersion4();
        var actor = ActorReference.ForPlatformOperator(Uuid.CreateVersion4(), "Operator");
        var recordedAt = new DateTimeOffset(2026, 10, 8, 12, 0, 0, TimeSpan.Zero);
        await FirmStaffFacts.RegisterAsync(provider, staffId, Uuid.CreateVersion4(), "attest",
            "Explicit test directory source", actor, recordedAt);
        await FirmStaffFacts.SetStatusAsync(provider, staffId, false, "Original status source",
            recordedAt.AddMinutes(1));
        await FirmStaffFacts.SetStatusAsync(provider, staffId, true, "Later status source", recordedAt.AddMinutes(2));
        var cause = await ReadStatusChangeAsync(provider, staffId, "Original status source");

        // Act
        var retained = await ProgramManagementServices.HydrateAsync(provider, new FirmStaffRecord(staffId));

        await using var scope = provider.CreateAsyncScope();
        var history = await FirmStaffHistory.ReadAsync(scope.ServiceProvider.GetRequiredService<IDomainEventReader>(), retained, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(3UL, retained.Revision);
        Assert.True(history.Matches(cause));
        Assert.False(Matches(cause with { Reason = "Another status reason" }));
        Assert.False(Matches(cause with { ChangeKind = "register" }));
        Assert.False(Matches(cause with { Revision = 3 }));
        Assert.False(Matches(cause with
        {
            StaffContent = cause.StaffContent with { Sha256 = new string('f', 64) },
        }));
        Assert.False(Matches(cause with
        {
            Operation = cause.Operation with { LogicalId = Uuid.CreateVersion4() },
        }));

        bool Matches(FirmStaffChangeRecorded candidate)
        {
            candidate.AttachMetadata(cause.Metadata);
            return history.Matches(candidate);
        }
    }

    static async Task<FirmStaffChangeRecorded> ReadStatusChangeAsync(IServiceProvider provider, Uuid staffId,
        string reason)
    {
        await using var scope = provider.CreateAsyncScope();
        await foreach (var record in scope.ServiceProvider.GetRequiredService<IDomainEventReader>()
                           .ReadAsync(new FirmStaffRecord(staffId).Stream, 0))
            if (record.Event is FirmStaffChangeRecorded { ChangeKind: "status" } change && change.Reason == reason)
                return change;
        throw new InvalidOperationException("The original status change was not recorded.");
    }
}
