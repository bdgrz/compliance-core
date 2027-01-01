using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Controls.Services;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Processes;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.Responsibilities.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Models;
using Badger.Features.Content.Persistence;
using Badger.Features.Controls.Aggregates;
using Badger.Features.Controls.Commands;
using Badger.Features.Controls.Events;
using Badger.Features.Controls.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Responsibilities.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.Features.Controls.Tests;

/// <summary>Direct ControlDraft owner tests for preparation admission against replayed native history.</summary>
public sealed class ControlDraftAggregateTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid ProgramId = Uuid.CreateVersion4();
    static readonly Uuid AuthorId = Uuid.CreateVersion4();

    [Fact]
    public void ShouldAdmitCreationGivenEmptyOwner()
    {
        // Arrange
        var id = ControlDraft.IdFor(TenantId, ProgramId, "AGG-NEW");
        var owner = new ControlDraft(TenantId, id);

        // Act
        var result = owner.Prepare(ProgramId, null, creating: true);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.False(owner.IsCreated);
        Assert.Equal(0, owner.Revision);
        Assert.Equal(id, owner.Id);
    }

    [Fact]
    public void ShouldReportNotFoundGivenEmptyOwnerWhenPreparingMutation()
    {
        // Arrange
        var id = ControlDraft.IdFor(TenantId, ProgramId, "AGG-EMPTY");
        var owner = new ControlDraft(TenantId, id);

        // Act
        var result = owner.Prepare(ProgramId, 1);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.NotFound, result.Error!.Kind);
    }

    [Fact]
    public async Task ShouldConflictGivenExistingControlWhenPreparingCreation()
    {
        // Arrange
        await using var source = new ControlSourceFixture();
        var id = await CreateAsync(source, "AGG-DUP");
        var owner = await source.Reader.HydrateAsync(new ControlDraft(TenantId, id), TestContext.Current.CancellationToken);

        // Act
        var result = owner.Prepare(ProgramId, null, creating: true);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error!.Kind);
        Assert.Equal(1, owner.Revision);
        Assert.Equal(1, owner.NativeSequence);
    }

    [Fact]
    public async Task ShouldReportNotFoundGivenOtherProgramWhenPreparingMutation()
    {
        // Arrange
        await using var source = new ControlSourceFixture();
        var id = await CreateAsync(source, "AGG-PROGRAM");
        var owner = await source.Reader.HydrateAsync(new ControlDraft(TenantId, id), TestContext.Current.CancellationToken);

        // Act
        var result = owner.Prepare(Uuid.CreateVersion4(), 1);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.NotFound, result.Error!.Kind);
        Assert.Equal(ProgramId, owner.ProgramId);
    }

    [Fact]
    public async Task ShouldConflictGivenStaleExpectedRevisionAfterContentRevision()
    {
        // Arrange
        await using var source = new ControlSourceFixture();
        var id = await CreateAsync(source, "AGG-STALE");
        await ReviseAsync(source, id);
        var owner = await source.Reader.HydrateAsync(new ControlDraft(TenantId, id), TestContext.Current.CancellationToken);

        // Act
        var result = owner.Prepare(ProgramId, 1);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error!.Kind);
        Assert.Contains("Current revision: 2", result.Error.Message, StringComparison.Ordinal);
        Assert.Equal(2, owner.Revision);
    }

    [Fact]
    public async Task ShouldAdmitMutationGivenCurrentOrOmittedExpectedRevision()
    {
        // Arrange
        await using var source = new ControlSourceFixture();
        var id = await CreateAsync(source, "AGG-CURRENT");
        await ReviseAsync(source, id);
        var owner = await source.Reader.HydrateAsync(new ControlDraft(TenantId, id), TestContext.Current.CancellationToken);

        // Act
        var current = owner.Prepare(ProgramId, 2);
        var omitted = owner.Prepare(ProgramId, null);

        // Assert
        Assert.True(current.IsSuccess);
        Assert.True(omitted.IsSuccess);
        Assert.True(owner.IsVisible);
        Assert.True(owner.HasOpenDraft);
        Assert.Equal(2, owner.NativeSequence);
    }

    [Fact]
    public async Task ShouldHideControlGivenReplayedDiscardWhenPreparingMutation()
    {
        // Arrange
        await using var source = new ControlSourceFixture();
        var id = await CreateAsync(source, "AGG-DISCARD");
        var rules = await source.Controls.RulesAsync(TenantId, ProgramId, id, TestContext.Current.CancellationToken);
        Assert.Null(rules.Discard(ProgramId, 1, "Not needed.", AuthorId, "Author", source.Clock.Now));
        await source.SeedAsync(rules);
        var owner = await source.Reader.HydrateAsync(new ControlDraft(TenantId, id), TestContext.Current.CancellationToken);

        // Act
        var mutation = owner.Prepare(ProgramId, 1);
        var recreation = owner.Prepare(ProgramId, null, creating: true);

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, mutation.Error!.Kind);
        Assert.Equal(RequestErrorKind.Conflict, recreation.Error!.Kind);
        Assert.True(owner.IsCreated);
        Assert.False(owner.IsVisible);
        Assert.False(owner.HasOpenDraft);
    }

    static async Task<Uuid> CreateAsync(ControlSourceFixture source, string identifier)
    {
        var id = ControlDraft.IdFor(TenantId, ProgramId, identifier);
        var rules = new ControlRules(TenantId, id);
        Assert.True(rules.Create(ProgramId, id, identifier, Content("Original"), AuthorId, "Author",
            source.Clock.Now).IsSuccess);
        await source.SeedAsync(rules);
        return id;
    }

    static async Task ReviseAsync(ControlSourceFixture source, Uuid id)
    {
        var rules = await source.Controls.RulesAsync(TenantId, ProgramId, id);
        Assert.Null(rules.Revise(ProgramId, 1, Content("Revised"), AuthorId, "Author",
            source.Clock.Now.AddMinutes(1)));
        await source.SeedAsync(rules);
    }

    static ControlDraftContent Content(string title) => new(title, "Review access", "Management reviews access",
        "The security lead reviews access quarterly", ["Dated review record"]);
}
