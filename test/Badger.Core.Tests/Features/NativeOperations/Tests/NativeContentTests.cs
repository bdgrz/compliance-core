using Badger.Execution.Persistence;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Persistence;
using Badger.Features.Content.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Criteria.Models;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.NativeOperations.Tests;

/// <summary>The shared content and provenance helpers that criteria and evaluation owners freeze their operations with.</summary>
public sealed class NativeContentTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();

    static FitzKvImmutableContentStore Store() => new(new PersistenceKvClient(new InMemoryKvClient()));

    [Fact]
    public async Task ShouldReplayTheFrozenViewGivenCommittedAndReplayedOutcomes()
    {
        // Arrange
        var store = Store();
        var registration = new Badger.Features.Criteria.Models.CriteriaTextOverlayRegistration(
            Uuid.CreateVersion4(), "CC6.1", 3);
        var (response, result) = await NativeContent.FreezeAsync(store, TenantId, "test.registration.v1", registration, TestContext.Current.CancellationToken);
        var first = NativeFacts.Ref();
        var fact = new NativeFactReference(new EventStreamAddress(TenantId.ToString(), "probes", "one"),
            Uuid.CreateVersion4(), 1);

        // Act
        var committed = await NativeContent.ResponseAsync<Badger.Features.Criteria.Models.CriteriaTextOverlayRegistration>(
            store, TenantId, Result<AcceptedAppendResult>.Success(new AcceptedAppendResult.Committed(fact, 1, first,
                response)), TestContext.Current.CancellationToken);
        var replayed = await NativeContent.ResponseAsync<Badger.Features.Criteria.Models.CriteriaTextOverlayRegistration>(
            store, TenantId, Result<AcceptedAppendResult>.Success(new AcceptedAppendResult.Replayed(fact, first,
                response)), TestContext.Current.CancellationToken);
        var conflict = await NativeContent.ResponseAsync<Badger.Features.Criteria.Models.CriteriaTextOverlayRegistration>(
            store, TenantId, Result<AcceptedAppendResult>.Success(AcceptedAppendResult.Conflict.Instance), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(registration, committed.Value);
        Assert.Equal(registration, replayed.Value);
        Assert.Equal(RequestErrorKind.Conflict, conflict.Error?.Kind);
        Assert.Equal(200, response.HttpStatus);
        Assert.Equal("mutation-result-content.v1", result.Schema);
    }

    [Fact]
    public async Task ShouldFreezeAnEmptyResultGivenUnitOutcome()
    {
        // Arrange
        var store = Store();
        var (response, _) = await NativeContent.FreezeUnitAsync(store, TenantId, TestContext.Current.CancellationToken);
        var fact = new NativeFactReference(new EventStreamAddress(TenantId.ToString(), "probes", "one"),
            Uuid.CreateVersion4(), 1);

        // Act
        var committed = NativeContent.UnitOutcome(Result<AcceptedAppendResult>.Success(
            new AcceptedAppendResult.Committed(fact, 1, NativeFacts.Ref(), response)));
        var conflict = NativeContent.UnitOutcome(Result<AcceptedAppendResult>.Success(AcceptedAppendResult.Conflict.Instance));
        var failed = NativeContent.UnitOutcome(Result<AcceptedAppendResult>.Failure(
            new RequestError(RequestErrorKind.NotFound, "Missing.")));

        // Assert
        Assert.True(committed.IsSuccess);
        Assert.Equal(UnitResult.Schema, response.ResultSchema);
        Assert.Equal(RequestErrorKind.Conflict, conflict.Error?.Kind);
        Assert.Equal(RequestErrorKind.NotFound, failed.Error?.Kind);
    }

    [Fact]
    public async Task ShouldReadVerifiedContentOnlyInTheTenantRealmGivenAnotherTenant()
    {
        // Arrange
        var store = Store();
        var reference = await NativeContent.WriteAsync(store, TenantId, "test.text.v1", new UnitResult(), TestContext.Current.CancellationToken);

        // Act
        var read = await NativeContent.ReadAsync<UnitResult>(store, TenantId, reference, TestContext.Current.CancellationToken);
        var other = await Record.ExceptionAsync(() => NativeContent.ReadAsync<UnitResult>(store, Uuid.CreateVersion4(),
            reference, TestContext.Current.CancellationToken));

        // Assert
        Assert.NotNull(read);
        Assert.IsType<ImmutableContentUnavailableException>(other);
    }

    [Fact]
    public void ShouldBindOwnerEpisodeAndSignedExpectedRevisionGivenRootProvenance()
    {
        // Arrange
        var owner = new EventStreamAddress(TenantId.ToString(), "probes", "one");
        var actor = ActorReference.ForMember(Uuid.CreateVersion4(), "Member");
        var logicalId = Uuid.CreateVersion4();

        // Act
        var update = RootOperation.Provenance(logicalId, "Update", owner, actor, 4, new string('d', 64), NativeFacts.Now);
        var creation = RootOperation.Provenance(logicalId, "Create", owner, actor, null, new string('d', 64),
            NativeFacts.Now);

        // Assert
        Assert.Equal(4UL, update.OriginalExpectedRevision);
        Assert.Null(creation.OriginalExpectedRevision);
        Assert.Equal((logicalId, logicalId, owner, owner, owner), (update.LogicalId, update.RootOperationId, update.Owner,
            update.AffectedOwner, update.ExpectedRevisionOwner));
        Assert.Equal(RootOperation.InitialEpisode, update.Episode);
        Assert.Throws<ArgumentOutOfRangeException>(() => RootOperation.Provenance(logicalId, "Update", owner, actor, -1,
            new string('d', 64), NativeFacts.Now));
    }
}
