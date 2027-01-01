using System.Security.Claims;
using System.Text.Json;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.Content.Persistence;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Criteria.Models;
using Badger.Features.Criteria.Services;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Incidents.Rules;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Aggregates;
using Badger.Features.Programs.Commands;
using Badger.Features.Programs.Events;
using Badger.Features.Programs.Handlers;
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Programs.Rules;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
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
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
namespace Badger.Tests.Features.Criteria.Tests;

public sealed class CriteriaCatalogTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid ProgramId = Uuid.CreateVersion4();
    static readonly Uuid MemberId = Uuid.CreateVersion4();
    static readonly DateTimeOffset Now = new(2026, 9, 23, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ShouldRejectInvalidEntriesGivenDuplicateIdOrOrphanFocus()
    {
        // Arrange
        var edition = CriteriaCatalog.Platform.Edition;
        var criterion = new Criterion(edition.EditionId, "CC6.1", "CC6.1", "security",
            "criterion", null, "Protect access to system information.");
        var orphan = new Criterion(edition.EditionId, "bdgrz:orphan", null, "security",
            "point_of_focus", "CC9.9", "Review an absent parent.");

        // Act
        // Assert
        Assert.Throws<ArgumentException>(() => new CriteriaCatalog(edition, [criterion, criterion]));
        Assert.Throws<ArgumentException>(() => new CriteriaCatalog(edition, [criterion, orphan]));
    }

    [Theory]
    [InlineData("unsupported", "declared", "Declared note.")]
    [InlineData("security", "", "Declared note.")]
    [InlineData("security", " ", "Declared note.")]
    [InlineData("security", "declared", "")]
    [InlineData("security", "declared", " \n ")]
    public void ShouldRejectInvalidSupportMetadataGivenUnsupportedCategoryOrBlankDeclaration(
        string category, string code, string note)
    {
        // Arrange
        var platform = CriteriaCatalog.Platform;
        var edition = platform.Edition with
        {
            SupportGaps = [new CriteriaSupportGap(category, code, note)],
        };

        // Act
        // Assert
        Assert.Throws<ArgumentException>(() => new CriteriaCatalog(edition, platform.Entries));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShouldRejectDuplicateSupportIdentityGivenIdenticalOrConflictingNotes(bool conflicting)
    {
        // Arrange
        var platform = CriteriaCatalog.Platform;
        var gap = new CriteriaSupportGap("security", "declared", "Declared note.");
        var edition = platform.Edition with
        {
            SupportGaps = [gap, gap with { Note = conflicting ? "Conflicting note." : gap.Note }],
        };

        // Act
        // Assert
        Assert.Throws<ArgumentException>(() => new CriteriaCatalog(edition, platform.Entries));
    }

    [Fact]
    public void ShouldPreserveExactSupportMetadataGivenSeparatorsAndNewlines()
    {
        // Arrange
        var platform = CriteriaCatalog.Platform;
        var gap = new CriteriaSupportGap("security", "declared|code", "Declared|note\ncontinued.");
        var edition = platform.Edition with { SupportGaps = [gap] };

        // Act
        var catalog = new CriteriaCatalog(edition, platform.Entries);

        // Assert
        Assert.Equal(gap, Assert.Single(catalog.Edition.SupportGaps));
    }

    [Fact]
    public void ShouldKeepIdentifierUniquenessGivenTwoCompleteEditions()
    {
        // Arrange
        var first = CriteriaCatalog.Platform.Edition with
        {
            EditionId = Uuid.CreateVersion4(),
            EditionLabel = "test_complete_first",
            IsComplete = true,
        };
        var second = first with
        {
            EditionId = Uuid.CreateVersion4(),
            EditionLabel = "test_complete_second",
        };
        var firstEntry = new Criterion(first.EditionId, "CC6.1", "CC6.1", "security",
            "criterion", null, "Protect logical access in this test edition.");
        var secondEntry = firstEntry with
        {
            EditionId = second.EditionId,
            Summary = "Keep the second test edition separate.",
        };

        // Act
        var catalog = new CriteriaCatalog([first, second], [firstEntry, secondEntry]);

        // Assert
        Assert.Equal(2, catalog.Editions.Count);
        Assert.True(catalog.GetEdition(first.EditionId)?.IsComplete);
        Assert.True(catalog.GetEdition(second.EditionId)?.IsComplete);
        Assert.Equal(firstEntry, catalog.GetEntry(first.EditionId, "CC6.1"));
        Assert.Equal(secondEntry, catalog.GetEntry(second.EditionId, "CC6.1"));
        Assert.Equal(firstEntry, Assert.Single(catalog.ListEntries(first.EditionId,
            "security", "criterion", null)));
    }

    [Fact]
    public async Task ShouldKeepExactEditionSelectionGivenExplicitRemap()
    {
        // Arrange
        var foundation = CriteriaCatalog.Platform.Edition;
        var firstEdition = foundation with
        {
            EditionId = Uuid.CreateVersion4(),
            EditionLabel = "test_complete_first",
            IsComplete = true,
        };
        var secondEdition = firstEdition with
        {
            EditionId = Uuid.CreateVersion4(),
            EditionLabel = "test_complete_second",
        };
        var catalog = new CriteriaCatalog([firstEdition, secondEdition],
        [
            new(firstEdition.EditionId, "CC6.1", "CC6.1", "security", "criterion", null,
                "Test first edition."),
            new(secondEdition.EditionId, "CC6.1", "CC6.1", "security", "criterion", null,
                "Test second edition."),
        ]);
        var first = catalog.Editions[0].EditionId;
        var second = catalog.Editions[1].EditionId;
        var program = new ProgramRules(TenantId, ProgramId);
        var plan = new ProgramPlan(null, null, null, null, null, null);
        Assert.Null(program.Create("SOC 2", plan, MemberId, "Lead", Now));

        // Act
        var selected = program.SelectCriteriaEdition(1, first, MemberId, "Lead", Now.AddMinutes(1));
        var stale = program.SelectCriteriaEdition(1, second, MemberId, "Lead", Now.AddMinutes(2));
        var remapped = program.SelectCriteriaEdition(2, second, MemberId, "Lead", Now.AddMinutes(3));
        await using var native = new ProgramNativeFixture();
        var events = await ProgramSeeds.FactsAsync(native.Content, program);

        // Assert
        Assert.Null(selected);
        Assert.Equal(CommandFailureCode.VersionConflict, stale?.Code);
        Assert.Null(remapped);
        Assert.Equal(second, program.CriteriaEditionId);
        Assert.Collection(events,
            ev => Assert.IsType<ProgramCreated>(ev),
            ev => Assert.Equal(first, Assert.IsType<ProgramCriteriaEditionSelected>(ev).EditionId),
            ev => Assert.Equal(second, Assert.IsType<ProgramCriteriaEditionSelected>(ev).EditionId));
    }

    [Fact]
    public async Task ShouldRejectSelectionGivenEditionHasNoPublishedSource()
    {
        // Arrange
        await using var fixture = new StoreFixture();
        var content = new FitzKvImmutableContentStore(new InMemoryKvClient());
        var published = Uuid.CreateVersion4();
        var unpublished = Uuid.CreateVersion4();
        var authority = new ProgramSeeds.FixturePublicationAuthority(published);
        var operations = ProgramSeeds.Operations(fixture.Repository, fixture.Repository, fixture.Store, content,
            publication: authority);
        var actor = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("iss", "bdgrz"), new Claim("sub", Uuid.CreateVersion4().ToString())],
            "BdgrzSession"));
        var create = new RequestContext<CreateProgram>(new CreateProgram(ProgramId, TenantId, "SOC 2",
            new ProgramPlan(null, null, null, null, null, null), published), actor);
        Assert.True((await new CreateProgramHandler(operations).HandleAsync(create, CancellationToken.None)).IsSuccess);
        var handler = new SelectProgramCriteriaEditionHandler(operations);
        var request = new SelectProgramCriteriaEdition(Uuid.CreateVersion4(), TenantId, ProgramId, 1,
            unpublished);

        // Act
        var result = await handler.HandleAsync(new RequestContext<SelectProgramCriteriaEdition>(
            request, actor),
            CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.NotFound, result.Error.Kind);
        await foreach (var record in fixture.Store.ReadAsync(
                           new ComplianceProgram(TenantId, ProgramId).Stream, 0,
                           CancellationToken.None))
            Assert.IsNotType<ProgramCriteriaEditionSelected>(record.Event);
    }

    [Fact]
    public void ShouldIgnoreRetryGivenSameEditionAlreadySelected()
    {
        // Arrange
        var editionId = CriteriaCatalog.Platform.Edition.EditionId;
        var program = new ProgramRules(TenantId, ProgramId);
        Assert.Null(program.Create("SOC 2", new ProgramPlan(null, null, null, null, null, null),
            MemberId, "Lead", Now));
        Assert.Null(program.SelectCriteriaEdition(1, editionId, MemberId, "Lead", Now));

        // Act
        var retry = program.SelectCriteriaEdition(1, editionId, MemberId, "Lead", Now.AddMinutes(1));

        // Assert
        Assert.Null(retry);
        Assert.Equal(2, program.Revision);
        Assert.Equal(2, program.AppliedChanges.Count);
    }

    [Fact]
    public void ShouldRejectStaleRetryGivenEditionReselectedAfterInterveningChange()
    {
        // Arrange
        var first = Uuid.CreateVersion4();
        var second = Uuid.CreateVersion4();
        var program = new ProgramRules(TenantId, ProgramId);
        Assert.Null(program.Create("SOC 2", new ProgramPlan(null, null, null, null, null, null),
            MemberId, "Lead", Now));
        Assert.Null(program.SelectCriteriaEdition(1, first, MemberId, "Lead", Now));
        Assert.Null(program.SelectCriteriaEdition(2, second, MemberId, "Lead", Now));
        Assert.Null(program.SelectCriteriaEdition(3, first, MemberId, "Lead", Now));

        // Act
        var staleRetry = program.SelectCriteriaEdition(1, first, MemberId, "Lead", Now);
        var arbitrary = program.SelectCriteriaEdition(99, first, MemberId, "Lead", Now);
        var exactRetry = program.SelectCriteriaEdition(3, first, MemberId, "Lead", Now);

        // Assert
        Assert.Equal(CommandFailureCode.VersionConflict, staleRetry?.Code);
        Assert.Equal(CommandFailureCode.VersionConflict, arbitrary?.Code);
        Assert.Null(exactRetry);
        Assert.Equal(4, program.Revision);
        Assert.Equal(4, program.AppliedChanges.Count);
    }

    [Fact]
    public async Task ShouldPersistExactEditionAndReplayRevisionGivenStoredSelections()
    {
        // Arrange
        await using var fixture = new StoreFixture();
        var content = new FitzKvImmutableContentStore(new InMemoryKvClient());
        var first = CriteriaCatalog.Platform.Edition;
        var second = first with { EditionId = Uuid.CreateVersion4(), EditionLabel = "test_second" };
        var initialEdition = Uuid.CreateVersion4();
        var authority = new ProgramSeeds.FixturePublicationAuthority(initialEdition, first.EditionId, second.EditionId);
        var operations = ProgramSeeds.Operations(fixture.Repository, fixture.Repository, fixture.Store, content,
            publication: authority);
        var actor = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("iss", "bdgrz"), new Claim("sub", Uuid.CreateVersion4().ToString())],
            "BdgrzSession"));
        var create = new CreateProgramHandler(operations);
        var creation = new RequestContext<CreateProgram>(new CreateProgram(Uuid.CreateVersion4(), TenantId, "SOC 2",
            new ProgramPlan(null, null, null, null, null, null), initialEdition), actor);
        Assert.True((await create.HandleAsync(creation, CancellationToken.None)).IsSuccess);
        var programId = creation.Request.ProgramId;
        var select = new SelectProgramCriteriaEditionHandler(operations);
        Task<Result> SelectAsync(long revision, Uuid editionId) => select.HandleAsync(
            new RequestContext<SelectProgramCriteriaEdition>(
                new SelectProgramCriteriaEdition(Uuid.CreateVersion4(), TenantId, programId, revision, editionId),
                actor), CancellationToken.None).AsTask();

        // Act
        var selected = await SelectAsync(1, first.EditionId);
        var retried = await SelectAsync(1, first.EditionId);
        var staleRemap = await SelectAsync(1, second.EditionId);
        var remapped = await SelectAsync(2, second.EditionId);
        var unknown = await SelectAsync(3, Uuid.CreateVersion4());
        var stored = new List<ProgramCriteriaEditionSelected>();
        await foreach (var record in fixture.Store.ReadAsync(
                           new ComplianceProgram(TenantId, programId).Stream, 0,
                           CancellationToken.None))
            if (record.Event is ProgramCriteriaEditionSelected { ChangeCount: 1 } selection)
                stored.Add(selection);
        using var wire = JsonDocument.Parse(JsonSerializer.Serialize(stored[0],
            ComplianceCoreJsonContext.Default.ProgramCriteriaEditionSelected));

        // Assert
        Assert.True(selected.IsSuccess);
        Assert.True(retried.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, staleRemap.Error?.Kind);
        Assert.True(remapped.IsSuccess);
        Assert.Equal(RequestErrorKind.NotFound, unknown.Error?.Kind);
        Assert.Collection(stored,
            ev => Assert.Equal((2L, first.EditionId), (ev.Revision, ev.EditionId)),
            ev => Assert.Equal((3L, second.EditionId), (ev.Revision, ev.EditionId)));
        Assert.Equal(first.EditionId.ToString(),
            wire.RootElement.GetProperty("edition_id").GetString());
        Assert.Equal("member", wire.RootElement.GetProperty("operation").GetProperty("actor").GetProperty("kind")
            .GetString());
    }
}
