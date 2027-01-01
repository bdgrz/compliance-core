using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Commitments.Rules;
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
using Badger.Features.Responsibilities.Models;
using Badger.Features.Responsibilities.Services;
using Badger.Features.Retention.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SourceUse.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Commitments.Aggregates;
using Badger.Features.Responsibilities.Commands;
using Badger.Features.Responsibilities.Events;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Responsibilities.Tests;

public sealed class ResponsibilityScopedIdentityTests
{
    [Fact]
    public async Task ShouldRetainBothNativeScopesAndRevokeOnlyTargetGivenReusedLocalAssignmentCommand()
    {
        // Arrange
        await using var native = new CommitmentProjectionScenario();
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var shared = Uuid.CreateVersion4();
        var member = Uuid.CreateVersion4();
        var administrator = Uuid.CreateVersion4();
        var now = new DateTimeOffset(2026, 10, 24, 12, 0, 0, TimeSpan.Zero);
        var drafts = new List<CommitmentRules>();
        foreach (var identifier in new[] { "SC-ONE", "SC-TWO" })
        {
            var draft = CommitmentDraft.IdFor(tenant, program, "service_commitment", identifier);
            var rules = new CommitmentRules(tenant, draft);
            Assert.True(rules.Create(program, Uuid.CreateVersion4(), Uuid.CreateVersion4(), "service_commitment", identifier,
                "Protect customer data", "Security commitment", "MSA 4.1", Uuid.CreateVersion4(), "Author", now).IsSuccess);
            var scope = new ResponsibilityScope("commitment", draft, draft, 1);
            Assert.Null(rules.AssignResponsibility(scope, shared, member, ResponsibilityType.AssignedReviewer,
                administrator, "Administrator", now, now, null, []));
            await native.PublishAsync(rules);
            drafts.Add(rules);
        }
        var assigned = (await native.ReadAsync(tenant)).OfType<ResponsibilityAssigned>().ToArray();
        Assert.Equal(2, assigned.Length);
        Assert.All(assigned, fact => Assert.NotNull(fact.Operation));
        var index = new FitzMemberResponsibilityIndex(native.Kv);
        var identity = new CheckpointIdentity(FitzMemberResponsibilityIndex.ProjectorName, EventStreamPattern.ForPattern(tenant.ToString()));

        // Act
        await ProjectAsync(index, identity, assigned);
        var before = await index.GetAsync(tenant, member, TestContext.Current.CancellationToken);
        var firstScope = assigned.Single(fact => fact.Scope.RecordId == drafts[0].Id).Scope;
        Assert.Null(drafts[0].RevokeResponsibility(firstScope, shared, administrator, "Administrator", now.AddMinutes(1), "Transferred"));
        var revoked = Assert.Single((await native.PublishAsync(drafts[0])).OfType<ResponsibilityRevoked>());
        await ProjectAsync(index, identity, [revoked]);
        var after = await index.GetAsync(tenant, member, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(2, before.Count);
        Assert.Equal(2, before.Select(assignment => assignment.Scope).Distinct().Count());
        Assert.All(before, assignment => Assert.Equal(shared, assignment.AssignmentId));
        Assert.Equal(2, after.Count);
        Assert.NotNull(after.Single(assignment => assignment.Scope == firstScope).RevokedAt);
        Assert.Null(after.Single(assignment => assignment.Scope != firstScope).RevokedAt);
        Assert.Empty(await index.GetAsync(Uuid.CreateVersion4(), member, TestContext.Current.CancellationToken));
    }

    static async Task ProjectAsync(FitzMemberResponsibilityIndex index, CheckpointIdentity identity,
        IReadOnlyList<DomainEvent> facts)
    {
        await using var batch = await index.BeginAsync(new ProjectionBatchContext(identity, ProjectionCheckpoint.Start));
        foreach (var fact in facts)
            await index.ApplyAsync(fact);
        await batch.CommitAsync(ProjectionCheckpoint.Start);
    }
}
