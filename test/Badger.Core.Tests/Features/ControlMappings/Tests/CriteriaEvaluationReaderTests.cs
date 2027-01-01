using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.ControlMappings.Readers;
using Badger.Features.Evaluations.Models;
using Badger.Features.Evaluations.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.Features.ControlMappings.Tests;

/// <summary>
///     The owner-stream readers discover lines from committed facts only, scope them to one program, expose a fence
///     that changes with any write, and fail closed when an operation id names two owners.
/// </summary>
public sealed class CriteriaEvaluationReaderTests
{
    static readonly DateTimeOffset At = NativeFacts.Now;

    static ServiceProvider Provider() => ProgramManagementServices.Build(new RecordingPermissionAuthorizer(allowed: true),
        static _ => { });

    [Fact]
    public async Task ShouldScopeMappingLinesToTheProgramAndMoveTheFenceGivenEveryWrite()
    {
        // Arrange
        await using var provider = Provider();
        var (tenant, program, other) = (Uuid.CreateVersion4(), Uuid.CreateVersion4(), Uuid.CreateVersion4());
        var (control, version, edition, member) = (Uuid.CreateVersion4(), Uuid.CreateVersion4(), Uuid.CreateVersion4(),
            Uuid.CreateVersion4());
        var first = await MappingSeeds.ProposeMappingAsync(provider, tenant, program, control, version, edition,
            "CC6.1", 0, "Restricts access.", "All systems.", member, "Author", At);
        await MappingSeeds.ProposeMappingAsync(provider, tenant, other, control, version, edition, "CC6.1", 0,
            "Another program.", "All systems.", member, "Author", At);
        await using var scope = provider.CreateAsyncScope();
        var mappings = scope.ServiceProvider.GetRequiredService<ControlMappingReader>();

        // Act
        var before = await mappings.ReadProgramAsync(tenant, program, TestContext.Current.CancellationToken);
        var again = await mappings.ReadProgramAsync(tenant, program, TestContext.Current.CancellationToken);
        await MappingSeeds.ReviewMappingAsync(provider, tenant, program, control, edition, "CC6.1", first, 1, "accept",
            "Fits.", Uuid.CreateVersion4(), "Reviewer", At.AddMinutes(1));
        var after = await mappings.ReadProgramAsync(tenant, program, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(before.Fence, again.Fence);
        Assert.NotEqual(before.Fence, after.Fence);
        Assert.Equal(1, before.Fence.Facts);
        Assert.Equal(2, after.Fence.Facts);
        var view = Assert.Single(after.Mappings);
        Assert.Equal(first, view.MappingId);
        Assert.Equal("active", view.Status);
        Assert.Equal(program, view.ProgramId);
    }

    [Fact]
    public async Task ShouldFailClosedGivenOneMappingProposalIdOnTwoTuples()
    {
        // Arrange
        await using var provider = Provider();
        var (tenant, program, control, version, edition, member) = (Uuid.CreateVersion4(), Uuid.CreateVersion4(),
            Uuid.CreateVersion4(), Uuid.CreateVersion4(), Uuid.CreateVersion4(), Uuid.CreateVersion4());
        var shared = Uuid.CreateVersion4();
        await MappingSeeds.ProposeMappingAsync(provider, tenant, program, control, version, edition, "CC6.1", 0,
            "One.", "All systems.", member, "Author", At, mappingId: shared);
        await MappingSeeds.ProposeMappingAsync(provider, tenant, program, control, version, edition, "CC6.2", 0,
            "Two.", "All systems.", member, "Author", At, mappingId: shared);
        await using var scope = provider.CreateAsyncScope();
        var mappings = scope.ServiceProvider.GetRequiredService<ControlMappingReader>();

        // Act
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await mappings.LocateAsync(tenant, program, shared, TestContext.Current.CancellationToken));
        var unknown = await mappings.LocateAsync(tenant, program, Uuid.CreateVersion4(), TestContext.Current.CancellationToken);
        var otherProgram = await mappings.LocateAsync(tenant, Uuid.CreateVersion4(), shared, TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains("more than one", failure.Message, StringComparison.Ordinal);
        Assert.Null(unknown);
        Assert.Null(otherProgram);
    }

    [Fact]
    public async Task ShouldScopeApplicabilityLinesAndFailClosedGivenOneDecisionIdOnTwoCriteria()
    {
        // Arrange
        await using var provider = Provider();
        var (tenant, program, other, edition, member) = (Uuid.CreateVersion4(), Uuid.CreateVersion4(),
            Uuid.CreateVersion4(), Uuid.CreateVersion4(), Uuid.CreateVersion4());
        var shared = Uuid.CreateVersion4();
        await MappingSeeds.ProposeNotApplicableAsync(provider, tenant, program, edition, "CC6.1", 0, "One.", member,
            "Author", At, shared);
        await MappingSeeds.ProposeNotApplicableAsync(provider, tenant, program, edition, "CC6.2", 0, "Two.", member,
            "Author", At, shared);
        await MappingSeeds.ProposeNotApplicableAsync(provider, tenant, other, edition, "CC6.1", 0, "Elsewhere.", member,
            "Author", At);
        await using var scope = provider.CreateAsyncScope();
        var applicability = scope.ServiceProvider.GetRequiredService<ApplicabilityReader>();

        // Act
        var snapshot = await applicability.ReadProgramAsync(tenant, program, TestContext.Current.CancellationToken);
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await applicability.LocateAsync(tenant, program, shared, TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal(2, snapshot.Decisions.Count);
        Assert.Equal(2, snapshot.Fence.Facts);
        Assert.Contains("more than one", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ShouldComposeEvaluationsPerProgramFromTheirOwnStreamsGivenManyEvaluations()
    {
        // Arrange
        await using var provider = Provider();
        var (tenant, program, other, control, version, plan, member) = (Uuid.CreateVersion4(), Uuid.CreateVersion4(),
            Uuid.CreateVersion4(), Uuid.CreateVersion4(), Uuid.CreateVersion4(), Uuid.CreateVersion4(),
            Uuid.CreateVersion4());
        var steps = new[]
        {
            new EvaluationProcedureStep("design", "inspection", [new EvaluationInspectedItem("record", "p", "v1")],
                "Defined."),
        };
        var ids = Enumerable.Range(0, 25).Select(static _ => Uuid.CreateVersion4()).ToArray();
        foreach (var id in ids)
            await EvaluationSeeds.StartAsync(provider, tenant, program, control, id, version, plan, 1, steps, member,
                "Owner", At);
        await EvaluationSeeds.StartAsync(provider, tenant, other, control, Uuid.CreateVersion4(), version, plan, 1,
            steps, member, "Owner", At);
        await using var scope = provider.CreateAsyncScope();
        var evaluations = scope.ServiceProvider.GetRequiredService<ControlEvaluationReader>();

        // Act
        var snapshot = await evaluations.ReadProgramAsync(tenant, program, TestContext.Current.CancellationToken);
        var listed = snapshot.ReadControl(control);

        // Assert
        Assert.Equal(26, snapshot.Fence.Facts);
        Assert.Equal(25, snapshot.Evaluations.Count);
        Assert.Equal(ids.Order(), listed.Select(static view => view.EvaluationId).Order());
        Assert.All(listed, view => Assert.Equal(1, view.Revision));
        Assert.NotNull(snapshot.Read(control, ids[7]));
        Assert.Null(snapshot.Read(Uuid.CreateVersion4(), ids[7]));
        Assert.Empty(snapshot.AwaitingReview());
    }
}
