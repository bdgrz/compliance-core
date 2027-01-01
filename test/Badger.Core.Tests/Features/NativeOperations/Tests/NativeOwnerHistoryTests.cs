using System.Runtime.CompilerServices;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Policies.Rules;
using Badger.Features.PolicyDistribution.History;
using Badger.Features.PolicyDistribution.Rules;
using Badger.Features.PolicyDistribution.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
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
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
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
using Badger.Features.PolicyDistribution.Aggregates;
using Badger.Features.PolicyDistribution.Commands;
using Badger.Features.PolicyDistribution.Events;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Tests.Features.NativeOperations.Tests;

[Trait("Category", "CassieIntegration")]
[Collection("Cassie test server")]
[Trait("Category", "CassieIntegration")]
public sealed class NativeOwnerHistoryTests
{
    static readonly TrainingRequirementContent Content = new("Security awareness", "Complete original content",
        PolicyAudience.CoreSecurity, null, "manual");

    [Fact]
    public async Task ShouldExcludeAuditSessionFactsGivenNativeHistoryAtCapturedOwnerCut()
    {
        // Arrange
        await using var host = await CampaignHost.CreateAsync();
        await host.SeedAsync();
        var id = TrainingRequirementIdentity.IdFor(host.Tenant, host.Program, "TR-SEC");
        var auditId = Uuid.CreateVersion4();
        var stream = new EventStreamAddress(host.Tenant.ToString(), "audit-sessions", auditId.ToString());
        DomainEvent audit = new HistoryAudit();
        audit.AttachMetadata(new DomainEventMetadata(Uuid.CreateVersion4(), auditId, 0, host.Clock.GetUtcNow(), IsAudit: true));
        await host.Provider.GetRequiredService<IEventStore>().AppendAsync(stream, 0, [audit], TestContext.Current.CancellationToken);
        var result = await host.SendAsync(new DefineTrainingRequirement(id, host.Tenant, host.Program, "TR-SEC", Content),
            host.Manager);
        Assert.True(result.IsSuccess, result.Error?.Message);
        var owner = await ProgramManagementServices.HydrateAsync(host.Provider, new TrainingRequirement(host.Tenant, id));

        // Act
        var facts = await TrainingRequirementHistory.FactsAsync(host.Events, owner, TestContext.Current.CancellationToken);
        var view = await TrainingRequirementRules.ViewAsync(host.Content, host.Events, owner, 1, CancellationToken.None);

        // Assert
        Assert.Equal(1UL, owner.CommittedStreamPosition);
        Assert.Equal(1UL, owner.Version);
        Assert.Equal(1, Assert.Single(facts).Version);
        Assert.Equal(Content.CourseName, view!.Content.CourseName);
    }

    [Fact]
    public async Task ShouldKeepOriginalHistoryCutGivenSuccessorCommitsDuringReadComposition()
    {
        // Arrange
        await using var host = await CampaignHost.CreateAsync();
        await host.SeedAsync();
        var id = await TrainingSeed.DefineAsync(host.Provider, host.Tenant, host.Program, "TR-SEC", Content,
            host.ManagerActor, host.Clock.GetUtcNow());
        var captured = await ProgramManagementServices.HydrateAsync(host.Provider, new TrainingRequirement(host.Tenant, id));
        await TrainingSeed.ReviseAsync(host.Provider, host.Tenant, id, "TR-SEC", 1,
            Content with { CourseName = "Successor" }, host.ManagerActor, host.Clock.GetUtcNow());

        // Act
        var facts = await TrainingRequirementHistory.FactsAsync(host.Events, captured, TestContext.Current.CancellationToken);
        var view = await TrainingRequirementRules.ViewAsync(host.Content, host.Events, captured, null, CancellationToken.None);
        var current = await host.SendAsync(new GetTrainingRequirement(host.Tenant, host.Program, id), host.Manager);

        // Assert
        Assert.Equal(1, Assert.Single(facts).Version);
        Assert.Equal(1, view!.LatestVersion);
        Assert.Equal(Content.CourseName, view.Content.CourseName);
        Assert.True(current.IsSuccess, current.Error?.Message);
        Assert.Equal(2, current.Value.Version);
        Assert.Equal("Successor", current.Value.Content.CourseName);
    }

    [Theory]
    [InlineData("missing", true)]
    [InlineData("foreign_stream", false)]
    [InlineData("physical_gap", false)]
    public async Task ShouldClassifyExactSourceFailureGivenMissingOrContradictoryHistory(string fault, bool transient)
    {
        // Arrange
        await using var host = await CampaignHost.CreateAsync();
        await host.SeedAsync();
        var id = await TrainingSeed.DefineAsync(host.Provider, host.Tenant, host.Program, "TR-SEC", Content,
            host.ManagerActor, host.Clock.GetUtcNow());
        var owner = await ProgramManagementServices.HydrateAsync(host.Provider, new TrainingRequirement(host.Tenant, id));
        var reader = new AlteredReader(host.Events, record => fault switch
        {
            "missing" => null,
            "foreign_stream" => record with
            {
                Stream = new EventStreamAddress(Uuid.CreateVersion4().ToString(),
                record.Stream.Area, record.Stream.Resource)
            },
            "physical_gap" => record with { ResourceOffset = record.ResourceOffset + 1 },
            _ => record,
        });

        // Act
        var error = await Record.ExceptionAsync(async () => await TrainingRequirementHistory.FactsAsync(reader, owner, TestContext.Current.CancellationToken));

        // Assert
        Assert.IsAssignableFrom<ImmutableContentIntegrityException>(error);
        Assert.Equal(transient, error is ImmutableContentUnavailableException);
    }

    [Fact]
    public async Task ShouldRejectWrongLogicalBodyDigestGivenVerifiedImmutableRequirementBytes()
    {
        // Arrange
        await using var host = await CampaignHost.CreateAsync();
        await host.SeedAsync();
        var id = await TrainingSeed.DefineAsync(host.Provider, host.Tenant, host.Program, "TR-SEC", Content,
            host.ManagerActor, host.Clock.GetUtcNow());
        var owner = await ProgramManagementServices.HydrateAsync(host.Provider, new TrainingRequirement(host.Tenant, id));
        var fact = Assert.IsType<TrainingRequirementDefined>(owner.Latest);

        // Act
        var error = await Record.ExceptionAsync(async () => await TrainingRequirementRules.ViewAsync(host.Content,
            fact with { ContentSha256 = new string('f', 64) }, 1, CancellationToken.None));

        // Assert
        Assert.IsType<ImmutableContentIntegrityException>(error);
    }

    sealed record HistoryAudit : DomainEvent;

    sealed class AlteredReader(IDomainEventReader inner, Func<DomainEventRecord, DomainEventRecord?> alter) : IDomainEventReader
    {
        public async IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamAddress stream, ulong fromOffset,
            [EnumeratorCancellation] CancellationToken ct)
        {
            await foreach (var record in inner.ReadAsync(stream, fromOffset, ct))
                if (alter(record) is { } changed)
                    yield return changed;
        }

        public async IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamPattern pattern, EventCursor cursor,
            [EnumeratorCancellation] CancellationToken ct)
        {
            await foreach (var record in inner.ReadAsync(pattern, cursor, ct))
                if (alter(record) is { } changed)
                    yield return changed;
        }
    }
}
