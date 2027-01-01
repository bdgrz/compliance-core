using System.Text.Json;
using Badger.Execution.Persistence;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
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
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Commands;
namespace Badger.Tests.Features.Workforce.Tests;

[Trait("Category", "CassieIntegration")]
public sealed class PersonNativeIdentityTests
{
    [Fact]
    public async Task ShouldUseExactPersonCreationIdentityGivenDifferentRequestDispatches()
    {
        // Arrange
        await using var fixture = await AttestWorkforceManagementWallTests.Fixture.CreateAsync();
        var personId = Uuid.CreateVersion4();
        var request = JsonSerializer.Deserialize(JsonSerializer.Serialize(new
        {
            tenant_id = fixture.TenantId,
            person_id = personId,
            display_name = "Grace Hopper",
            work_email = "grace@example.com"
        }), ComplianceCoreJsonContext.Default.RecordPerson)!;

        // Act
        var first = await fixture.BusAsync(request);
        var retry = await fixture.BusAsync(request);

        // Assert
        Assert.True(first.IsSuccess, first.Error?.Message);
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.Equal(personId, first.Value.PersonId);
        Assert.Equal(first.Value, retry.Value);
        var facts = await FactsAsync(fixture.Provider, new Person(fixture.TenantId, personId).Stream);
        Assert.Single(facts);
    }

    [Fact]
    public async Task ShouldReplayOriginalDetailsChangeReceiptGivenConsumedExpectedPersonRevision()
    {
        // Arrange
        await using var fixture = await AttestWorkforceManagementWallTests.Fixture.CreateAsync();
        var request = JsonSerializer.Deserialize(JsonSerializer.Serialize(new
        {
            command_id = Uuid.CreateVersion4(),
            tenant_id = fixture.TenantId,
            person_id = fixture.PersonId,
            expected_revision = 1L,
            display_name = "Ada King",
            work_email = "ada@example.com"
        }), ComplianceCoreJsonContext.Default.ChangePersonDetails)!;
        await using var scope = fixture.Provider.CreateAsyncScope();
        var bus = scope.ServiceProvider.GetRequiredService<IRequestBus>();
        var actor = ProgramManagementServices.Actor(fixture.UserId);
        var first = await bus.SendAsync(request, actor, TestContext.Current.CancellationToken);
        Assert.True(first.IsSuccess, first.Error?.Message);
        var before = await FactsAsync(fixture.Provider, new Person(fixture.TenantId, fixture.PersonId).Stream);

        // Act
        var retry = await bus.SendAsync(request, actor, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.Equal(before.Count, (await FactsAsync(fixture.Provider, new Person(fixture.TenantId, fixture.PersonId).Stream)).Count);
    }

    [Fact]
    public async Task ShouldReplayOriginalMembershipCorrelationGivenConsumedExpectedPersonRevision()
    {
        // Arrange
        await using var fixture = await AttestWorkforceManagementWallTests.Fixture.CreateAsync();
        var request = JsonSerializer.Deserialize(JsonSerializer.Serialize(new
        {
            command_id = Uuid.CreateVersion4(),
            tenant_id = fixture.TenantId,
            person_id = fixture.PersonId,
            expected_revision = 1L,
            user_id = fixture.UserId
        }), ComplianceCoreJsonContext.Default.CorrelatePersonMembership)!;
        await using var scope = fixture.Provider.CreateAsyncScope();
        var bus = scope.ServiceProvider.GetRequiredService<IRequestBus>();
        var actor = ProgramManagementServices.Actor(fixture.UserId);
        var first = await bus.SendAsync(request, actor, TestContext.Current.CancellationToken);
        Assert.True(first.IsSuccess, first.Error?.Message);
        var before = await FactsAsync(fixture.Provider, new Person(fixture.TenantId, fixture.PersonId).Stream);

        // Act
        var retry = await bus.SendAsync(request, actor, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.Equal(before.Count, (await FactsAsync(fixture.Provider, new Person(fixture.TenantId, fixture.PersonId).Stream)).Count);
    }

    [Fact]
    public async Task ShouldKeepActualNativePersonFactWithinFrameGivenLargeValidPersonalContact()
    {
        // Arrange
        await using var fixture = await AttestWorkforceManagementWallTests.Fixture.CreateAsync();
        var request = JsonSerializer.Deserialize(JsonSerializer.Serialize(new
        {
            tenant_id = fixture.TenantId,
            person_id = Uuid.CreateVersion4(),
            display_name = "Grace Hopper",
            personal_contact = new { personal_phone = new string('7', 450_000) }
        }), ComplianceCoreJsonContext.Default.RecordPerson)!;

        // Act
        var result = await fixture.BusAsync(request);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        var facts = await FactsAsync(fixture.Provider, new Person(fixture.TenantId, result.Value.PersonId).Stream);
        Assert.Single(facts);
        Assert.All(facts, fact => Assert.True(DomainEventPayload.Size(fact) <= DomainEventPayload.MaximumBytes,
            $"The actual native person fact is {DomainEventPayload.Size(fact)} bytes."));
    }

    static async Task<IReadOnlyList<DomainEvent>> FactsAsync(IServiceProvider services, EventStreamAddress stream)
    {
        await using var scope = services.CreateAsyncScope();
        var events = scope.ServiceProvider.GetRequiredService<IDomainEventReader>();
        var facts = new List<DomainEvent>();
        await foreach (var record in events.ReadAsync(stream, 0))
            facts.Add(record.Event);
        return facts;
    }
}
