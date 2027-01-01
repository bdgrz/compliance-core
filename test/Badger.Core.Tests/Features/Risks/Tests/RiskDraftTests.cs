using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Risks.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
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
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Risks.Tests;

public sealed class RiskDraftTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid ProgramId = Uuid.CreateVersion4();
    static readonly Uuid ActorId = Uuid.CreateVersion4();
    static readonly DateTimeOffset Now = new(2026, 9, 20, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ShouldConflictGivenCreateRetryWithChangedOriginalActor()
    {
        // Arrange
        var requestId = Uuid.CreateVersion4();
        var risk = new RiskDraftRules(TenantId, RiskDraft.IdFor(TenantId, ProgramId, "R-01"));
        Assert.True(risk.Create(ProgramId, requestId, "R-01", Content(), ActorId, "Original author", Now).IsSuccess);

        // Act
        var result = risk.Create(ProgramId, requestId, "R-01", Content(), Uuid.CreateVersion4(), "Different author", Now);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal(1, risk.Revision);
    }

    [Fact]
    public void ShouldKeepIdentifierUniqueWithinProgramGivenNormalizedCase()
    {
        // Arrange
        var otherProgram = Uuid.CreateVersion4();
        var otherTenant = Uuid.CreateVersion4();

        // Act
        var id = RiskDraft.IdFor(TenantId, ProgramId, "r-01");

        // Assert
        Assert.Equal(id, RiskDraft.IdFor(TenantId, ProgramId, " R-01 "));
        Assert.NotEqual(id, RiskDraft.IdFor(TenantId, otherProgram, "R-01"));
        Assert.NotEqual(id, RiskDraft.IdFor(otherTenant, ProgramId, "R-01"));
    }

    [Fact]
    public void ShouldReplayOnlyOriginalCreateAndRejectStaleRevisionGivenDraft()
    {
        // Arrange
        var requestId = Uuid.CreateVersion4();
        var riskId = RiskDraft.IdFor(TenantId, ProgramId, "R-01");
        var risk = new RiskDraftRules(TenantId, riskId);
        Assert.True(risk.Create(ProgramId, requestId, "r-01", Content(), ActorId,
            "Author", Now).IsSuccess);
        Assert.True(risk.Revise(ProgramId, 1, Content() with { Scenario = "Changed" },
            ActorId, "Editor", Now.AddMinutes(1)) is null);

        // Act
        var replay = risk.Create(ProgramId, requestId, "R-01", Content(), ActorId,
            "Author", Now);
        var duplicate = risk.Create(ProgramId, Uuid.CreateVersion4(), "R-01", Content(),
            ActorId, "Other", Now);
        var stale = risk.Revise(ProgramId, 1, Content(), ActorId, "Other", Now);
        var wrongProgram = risk.Revise(Uuid.CreateVersion4(), 2, Content(),
            ActorId, "Other", Now);

        // Assert
        Assert.True(replay.IsSuccess);
        Assert.Equal(riskId, replay.Value.RiskId);
        Assert.Equal(RequestErrorKind.Conflict, Assert.IsType<RequestError>(duplicate.Error).Kind);
        Assert.Equal(CommandFailureCode.VersionConflict, Assert.IsType<CommandFailure>(stale).Code);
        Assert.Equal(CommandFailureCode.MissingRecord,
            Assert.IsType<CommandFailure>(wrongProgram).Code);
        Assert.Equal(2, risk.Revision);
        Assert.Collection(risk.PendingChanges,
            ev => Assert.Equal(ActorId, Assert.IsType<RiskDraftCreatedContent>(ev).ActorMemberId),
            ev => Assert.Equal("Editor", Assert.IsType<RiskDraftRevisedContent>(ev).ActorDisplay));
    }

    [Fact]
    public void ShouldRejectInvalidAndOversizeDraftBeforeAppendGivenNewRisk()
    {
        // Arrange
        var risk = new RiskDraftRules(TenantId, Uuid.CreateVersion4());
        var requestId = Uuid.CreateVersion4();

        // Act
        var identifier = risk.Create(ProgramId, requestId, "R 01", Content(), ActorId,
            "Author", Now);
        var blank = risk.Create(ProgramId, requestId, "R-01",
            Content() with { Scenario = " " }, ActorId, "Author", Now);
        var huge = risk.Create(ProgramId, requestId, "R-01",
            Content() with { PotentialEffect = new string('e', 8001) },
            ActorId, "Author", Now);

        // Assert
        Assert.Equal(RequestErrorKind.Validation, Assert.IsType<RequestError>(identifier.Error).Kind);
        Assert.Equal(RequestErrorKind.Validation, Assert.IsType<RequestError>(blank.Error).Kind);
        Assert.Equal(RequestErrorKind.Validation, Assert.IsType<RequestError>(huge.Error).Kind);
        Assert.Empty(risk.PendingChanges);
    }

    static RiskDraftContent Content() => new("Provider outage",
        "An upstream provider is unavailable", "The service cannot process requests",
        "Management observation");
}
