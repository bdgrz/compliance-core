using System.Security.Claims;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Services;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Contracts;
using Badger.Features.Operations.Projections;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AuditPopulations.Queries;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Commands;
using Badger.Features.Operations.Handlers;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Operations.Tests;

public sealed class ObservationPeriodClosePreviewHandlerTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldReportSourceReadinessWithoutAdmittingCloseGivenExactCurrentPeriod(bool intervalEnded)
    {
        // Arrange
        await using var fixture = new TypeIIRangeFixture();
        var id = await fixture.StartPeriodAsync();
        var at = intervalEnded ? TypeIIRangeFixture.StartedAt.AddYears(1) : TypeIIRangeFixture.StartedAt;
        var sources = new Sources();
        var request = new PreviewObservationPeriodClose(fixture.TenantId, fixture.ProgramId, id);
        var handler = new PreviewObservationPeriodCloseHandler(fixture.Host.Reader, fixture.Host.Periods, sources, new FixedClock(at));

        // Act
        var result = await handler.HandleAsync(fixture.Context(request), CancellationToken.None);
        var owner = await fixture.Host.Reader.HydrateAsync(new TypeIIPeriod(fixture.TenantId, fixture.ProgramId, id), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(intervalEnded, result.Value!.Ready);
        Assert.Equal(4, result.Value.ExpectedOccurrenceCount);
        Assert.Equal(4, result.Value.ActualOccurrenceCount);
        Assert.Equal(at, result.Value.CalculatedAt);
        Assert.Equal(1, owner.Revision);
        Assert.Equal(2, owner.NativeSequence);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldReturnTypedFailureWithoutOwnerAppendGivenPreviewSourceCannotBeVerified(bool unavailable)
    {
        // Arrange
        await using var fixture = new TypeIIRangeFixture();
        var id = await fixture.StartPeriodAsync();
        var sources = new Sources { Failure = unavailable ? new ImmutableContentUnavailableException("Missing source.") : new ImmutableContentIntegrityException("Corrupt source.") };
        var request = new PreviewObservationPeriodClose(fixture.TenantId, fixture.ProgramId, id);
        var handler = new PreviewObservationPeriodCloseHandler(fixture.Host.Reader, fixture.Host.Periods, sources,
            new FixedClock(TypeIIRangeFixture.StartedAt.AddYears(1)));

        // Act
        var result = await handler.HandleAsync(fixture.Context(request), CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal(unavailable, result.Error!.IsTransient);
        Assert.Equal(1, (await fixture.PeriodAsync(id)).Revision);
    }

    [Fact]
    public async Task ShouldReturnPendingConflictGivenPeriodChangesDuringPreview()
    {
        // Arrange
        await using var fixture = new TypeIIRangeFixture();
        var id = await fixture.StartPeriodAsync();
        var source = new Sources
        {
            BeforeRead = async () =>
            {
                var generated = await fixture.Host.GenerateHandler(fixture.Clock).HandleAsync(fixture.Context(
                    new GenerateDueControlOccurrences(fixture.TenantId, fixture.ProgramId, id, fixture.FirstStart, "preview-race")), CancellationToken.None);
                Assert.True(generated.IsSuccess, generated.Error?.Message);
            },
        };
        var request = new PreviewObservationPeriodClose(fixture.TenantId, fixture.ProgramId, id);
        var handler = new PreviewObservationPeriodCloseHandler(fixture.Host.Reader, fixture.Host.Periods, source,
            new FixedClock(TypeIIRangeFixture.StartedAt.AddYears(1)));

        // Act
        var result = await handler.HandleAsync(fixture.Context(request), CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.True(result.Error!.IsTransient);
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public async Task ShouldHidePeriodWithoutReadingSourcesGivenDifferentProgram()
    {
        // Arrange
        await using var fixture = new TypeIIRangeFixture();
        var id = await fixture.StartPeriodAsync();
        var sources = new Sources();
        var request = new PreviewObservationPeriodClose(fixture.TenantId, Uuid.CreateVersion4(), id);
        var handler = new PreviewObservationPeriodCloseHandler(fixture.Host.Reader, fixture.Host.Periods, sources,
            new FixedClock(TypeIIRangeFixture.StartedAt.AddYears(1)));

        // Act
        var result = await handler.HandleAsync(fixture.Context(request), CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, result.Error?.Kind);
        Assert.Equal(0, sources.Calls);
    }

    sealed class FixedClock(DateTimeOffset at) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => at;
    }
    sealed class Sources : ITypeIIPeriodCloseReconciliation
    {
        public int Calls { get; private set; }
        public Exception? Failure { get; init; }
        public Func<Task>? BeforeRead { get; init; }
        public async ValueTask<Result<TypeIIPeriodCloseValidationContent>> ReadAsync(TypeIIPeriodReadSnapshot period, ClaimsPrincipal actor,
            Uuid requesterUserId, OperationProvenance operation, CancellationToken ct)
        {
            Calls++;
            if (BeforeRead is { } read)
                await read();
            if (Failure is { } error)
                throw error;
            var expected = period.View!.ExpectedOccurrences.Select(item => item.OccurrenceId).ToArray();
            return Result<TypeIIPeriodCloseValidationContent>.Success(new TypeIIPeriodCloseValidationContent(period.View.OpeningSourceReferences,
                expected, expected, [], [], [])
            { RecordedThrough = operation.AcceptedAt });
        }
    }
}
