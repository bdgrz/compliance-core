using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Tests.Testing;
using Badger.Features.Applications.History;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Readers;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Contracts;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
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
using Badger.Features.Applications.Aggregates;
using Badger.Features.Boundaries.Models;
using Badger.Features.Controls.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Applications.Tests;

public sealed class SystemInstanceReferenceActivityTests
{
    [Fact]
    public async Task ShouldReportTransientConflictGivenCommittedButUnprojectedInstanceReference()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var applicationId = Uuid.CreateVersion4();
        var instanceId = Uuid.CreateVersion4();
        var instance = new DeclaredSystemInstance(tenantId, instanceId);
        Assert.True(instance.Declare(applicationId, "Production", "production", null, null,
            Uuid.CreateVersion4(), "Manager", DateTimeOffset.UtcNow).IsSuccess);
        var directory = new FitzApplicationDirectory(new InMemoryKvClient());
        var activity = new EventSourcedApplicationInventoryActivity(new InstanceReader(instance),
            directory, new LegacySystemInstanceSource(directory, new InMemoryEventStore()));
        var boundaries = new GovernedBoundaryReferenceValidator(new NoServices(), activity);
        var controls = new GovernedControlApplicabilityReferenceValidator(activity);

        // Act
        var boundary = await boundaries.ValidateAsync(tenantId, Uuid.CreateVersion4(),
            new BoundaryContent("Scope", "readiness", ["security"],
            [
                new BoundaryScopeEntry(Uuid.CreateVersion4(), "inclusion", "system_instance",
                    "Production", instanceId, "Operations", "In scope", false),
            ]), TestContext.Current.CancellationToken);
        var control = await controls.ValidateAsync(tenantId, new ControlDraftContent("Title",
            "Objective", "Description", "Narrative", ["Evidence"], Applicability:
            [
                new ControlApplicabilityReference(Uuid.CreateVersion4(), "system_instance",
                    "Production", instanceId, "Applies", false),
            ]), TestContext.Current.CancellationToken);
        var absent = await controls.ValidateAsync(tenantId, new ControlDraftContent("Title",
            "Objective", "Description", "Narrative", ["Evidence"], Applicability:
            [
                new ControlApplicabilityReference(Uuid.CreateVersion4(), "system_instance",
                    "Missing", Uuid.CreateVersion4(), "Applies", false),
            ]), TestContext.Current.CancellationToken);

        // Assert
        foreach (var error in new[] { boundary.Error, control.Error })
        {
            var conflict = Assert.IsType<RequestError>(error);
            Assert.Equal(RequestErrorKind.Conflict, conflict.Kind);
            Assert.True(conflict.IsTransient);
        }
        var missing = Assert.IsType<RequestError>(absent.Error);
        Assert.Equal(RequestErrorKind.Conflict, missing.Kind);
        Assert.False(missing.IsTransient);
    }

    sealed class InstanceReader(DeclaredSystemInstance instance) : IAggregateReader
    {
        public ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate,
            CancellationToken ct = default) where TAggregate : Aggregate =>
            ValueTask.FromResult(aggregate is DeclaredSystemInstance && aggregate.Id == instance.Id
                ? (TAggregate)(Aggregate)instance : aggregate);
    }

    sealed class NoServices : IClientServiceActivity
    {
        public ValueTask<bool> IsActiveAsync(Uuid tenantId, Uuid programId, Uuid serviceId,
            CancellationToken ct = default) => ValueTask.FromResult(false);
    }
}
