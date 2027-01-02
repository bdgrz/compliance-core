using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AuditPopulations.Commands;
using Badger.Features.AuditPopulations.Aggregates;
using Badger.Features.AuditPopulations.Events;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditPopulations.Services;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Proofs.Models;
using Badger.Features.AccessControl.Models;
namespace Badger.Tests.Features.AuditPopulations.Tests;

public sealed class AuditPopulationAggregateTests
{
    [Fact]
    public void ShouldDeriveStreamFromTenantAndPopulationGivenDifferentSelectedCommands()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var populationId = Uuid.CreateVersion4();

        // Act
        var first = new AuditPopulation(tenantId, programId, populationId, Uuid.CreateVersion4());
        var second = new AuditPopulation(tenantId, programId, populationId, Uuid.CreateVersion4());

        // Assert
        Assert.Equal(first.Stream, second.Stream);
        Assert.Equal(populationId, first.Id);
        Assert.Equal(0, first.Revision);
        Assert.Null(first.Header);
    }

    [Fact]
    public void ShouldRefuseAndAppendNothingGivenLegacyFactWithoutCurrentContent()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var populationId = Uuid.CreateVersion4();
        var owner = new AuditPopulation(tenantId, Uuid.CreateVersion4(), populationId, Uuid.CreateVersion4());
        var legacy = new AuditPopulationFrozen(tenantId, populationId, 1, null, null!, DateTimeOffset.UnixEpoch);
        var cut = AuditPopulationPreparedCut.Of(owner);

        // Act
        var result = owner.Append(legacy, cut);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error!.Kind);
        Assert.Empty(new AggregateScenario<AuditPopulation>(owner).PendingEvents);
        Assert.Equal(0, owner.Revision);
    }

    [Fact]
    public void ShouldAppendDefinitionGivenHeaderOfItsOwnPopulation()
    {
        // Arrange
        var owner = Open();
        var scenario = new AggregateScenario<AuditPopulation>(owner);
        var header = Header(owner);

        // Act
        var result = AppendDefinition(owner, header);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.IsType<AuditPopulationDefinedV4>(Assert.Single(scenario.PendingEvents));
        Assert.Equal(header, owner.Header);
        Assert.Equal(1, owner.Revision);
    }

    [Theory]
    [InlineData("tenant")]
    [InlineData("program")]
    [InlineData("population")]
    [InlineData("definition")]
    [InlineData("period")]
    [InlineData("examination")]
    [InlineData("close")]
    [InlineData("close_hash")]
    [InlineData("actor")]
    [InlineData("display")]
    [InlineData("updated")]
    public void ShouldRefuseDefinitionWithoutFactGivenForeignOrIncompleteHeader(string defect)
    {
        // Arrange
        var owner = Open();
        var scenario = new AggregateScenario<AuditPopulation>(owner);
        var header = Header(owner);
        header = defect switch
        {
            "tenant" => header with { TenantId = Uuid.CreateVersion4() },
            "program" => header with { ProgramId = Uuid.CreateVersion4() },
            "population" => header with { PopulationId = Uuid.CreateVersion4() },
            "definition" => header with { DefinitionId = Uuid.Empty },
            "period" => header with { PeriodId = Uuid.Empty },
            "examination" => header with { ExaminationId = Uuid.Empty },
            "close" => header with { CloseSnapshotId = Uuid.Empty },
            "close_hash" => header with { CloseSnapshotSha256 = "invalid" },
            "actor" => header with { ActorMemberId = Uuid.Empty },
            "display" => header with { ActorDisplay = " " },
            _ => header with { UpdatedAt = default },
        };

        // Act
        var result = AppendDefinition(owner, header);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error!.Kind);
        Assert.Empty(scenario.PendingEvents);
        Assert.Null(owner.Header);
    }

    static AuditPopulation Open()
    {
        var populationId = Uuid.CreateVersion4();
        return new AuditPopulation(Uuid.CreateVersion4(), Uuid.CreateVersion4(), populationId, populationId);
    }

    static AuditPopulationHeader Header(AuditPopulation owner) => new(owner.TenantId, owner.ProgramId, owner.Id, owner.Id,
        Uuid.CreateVersion4(), Uuid.CreateVersion4(), "draft", 1, 1, 0, 0, 0, Uuid.CreateVersion4(), new string('a', 64),
        false, Uuid.CreateVersion4(), "Lead", DateTimeOffset.UnixEpoch);

    static Result AppendDefinition(AuditPopulation owner, AuditPopulationHeader header) => owner.AppendDefinition(header,
        Reference(AuditPopulationContent.StateSchema), Reference(AuditPopulationContent.DefineCommandSchema),
        Reference("audit-population-sources.v1"), RootOperation.Provenance(owner.Id, nameof(DefineAuditPopulation),
            owner.Stream, ActorReference.ForMember(header.ActorMemberId, "Lead"), null, new string('b', 64),
            DateTimeOffset.UnixEpoch),
        Reference("first-response-descriptor.v1"), Reference("mutation-result-content.v1"),
        AuditPopulationPreparedCut.Of(owner));

    static ImmutableContentRef Reference(string schema) => new(Uuid.CreateVersion4(), new string('c', 64), 2,
        "application/json", schema);
}
