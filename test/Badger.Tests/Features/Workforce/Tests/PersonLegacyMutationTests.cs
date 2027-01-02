using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Kernel.Services;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Proofs.Models;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Commands;
using Badger.Features.Workforce.Handlers;
using Badger.Features.Workforce.Models;
using Badger.Features.Workforce.Readers;
using Badger.Features.Workforce.Services;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Badger.Tests.Features.Workforce.Tests;

[Trait("Category", "CassieIntegration")]
public sealed class PersonLegacyMutationTests
{
    [Theory]
    [InlineData("changed")]
    [InlineData("unchanged")]
    [InlineData("stale")]
    [InlineData("missing")]
    [InlineData("invalid")]
    public async Task ShouldRefuseWithoutFactGivenRetiredGenericPersonMutation(string kind)
    {
        // Arrange
        await using var fixture = await AttestWorkforceManagementWallTests.Fixture.CreateAsync();
        await using var scope = fixture.Provider.CreateAsyncScope();
        var request = new RevisePerson(Uuid.CreateVersion4(), fixture.TenantId,
            kind == "missing" ? Uuid.CreateVersion4() : fixture.PersonId,
            kind == "stale" ? 9 : 1, kind switch
            {
                "unchanged" => "Ada",
                "invalid" => " ",
                _ => "Ada King",
            }, "ada@example.com");
        var before = await FactsAsync(scope.ServiceProvider, new Person(fixture.TenantId, request.PersonId).Stream);
        // Act
        var result = await ((IRequestHandler<RevisePerson, UnitResult>)
            ActivatorUtilities.CreateInstance<RevisePersonHandler>(scope.ServiceProvider))
            .HandleAsync(Context(request, fixture.UserId), CancellationToken.None);

        // Assert
        AssertRetired(result);
        Assert.Equal(before, await FactsAsync(scope.ServiceProvider, new Person(fixture.TenantId, request.PersonId).Stream));
    }

    [Fact]
    public async Task ShouldRefuseWithoutOwnerOrContentExecutionGivenRetiredGenericPersonWriter()
    {
        // Arrange
        var persistence = new ForbiddenPersistence();
        var operations = new PersonOperations(new NativeOperationExecutor(persistence, persistence, persistence),
            new PersonReader(persistence, new InMemoryEventStore(), persistence), persistence, TimeProvider.System);
        var services = new ServiceCollection();
        services.AddSingleton(operations);
        await using var provider = services.BuildServiceProvider();
        var request = new RevisePerson(Uuid.CreateVersion4(), Uuid.CreateVersion4(), Uuid.CreateVersion4(), 1, "Ada King");
        Result<UnitResult> result = default;

        // Act
        var failure = await Record.ExceptionAsync(async () =>
            result = await ((IRequestHandler<RevisePerson, UnitResult>)
                ActivatorUtilities.CreateInstance<RevisePersonHandler>(provider))
                .HandleAsync(Context(request, Uuid.CreateVersion4()), CancellationToken.None));

        // Assert
        Assert.Null(failure);
        AssertRetired(result);
        Assert.Equal(0, persistence.Calls);
    }

    static void AssertRetired(Result<UnitResult> result)
    {
        var error = Assert.IsType<RequestError>(result.Error);
        Assert.Equal(RequestErrorKind.Conflict, error.Kind);
        Assert.False(error.IsTransient);
        Assert.Equal("Generic person revision is retired; use ChangePersonDetails.", error.Message);
    }

    static Cntryl.Portia.RequestContext<RevisePerson> Context(RevisePerson request, Uuid userId) => new(request,
        new RequestDispatchContext(ProgramManagementServices.Actor(userId)));

    static async Task<DomainEvent[]> FactsAsync(IServiceProvider services, EventStreamAddress stream)
    {
        var facts = new List<DomainEvent>();
        await foreach (var record in services.GetRequiredService<IDomainEventReader>().ReadAsync(stream, 0))
            facts.Add(record.Event);
        return [.. facts];
    }

    sealed class ForbiddenPersistence : IAggregateReader, IAggregateExecutor, IImmutableContentStore
    {
        public int Calls { get; private set; }
        public ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate, CancellationToken ct = default)
            where TAggregate : Aggregate => ValueTask.FromException<TAggregate>(Unexpected());
        public ValueTask<Result> ExecuteAsync<TAggregate>(TAggregate aggregate, Func<TAggregate, AggregateOutcome> operation,
            IExecutionContext context, CancellationToken ct = default) where TAggregate : Aggregate =>
            ValueTask.FromException<Result>(Unexpected());
        public ValueTask<Result<TOut>> ExecuteAsync<TAggregate, TOut>(TAggregate aggregate,
            Func<TAggregate, AggregateOutcome<TOut>> operation, IExecutionContext context, CancellationToken ct = default)
            where TAggregate : Aggregate => ValueTask.FromException<Result<TOut>>(Unexpected());
        public Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid contentId, string schema, string mediaType,
            ReadOnlyMemory<byte> bytes, CancellationToken ct = default) => Task.FromException<ImmutableContentRef>(Unexpected());
        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference,
            CancellationToken ct = default) => Task.FromException<ReadOnlyMemory<byte>>(Unexpected());
        InvalidOperationException Unexpected()
        {
            Calls++;
            return new InvalidOperationException("A retired generic writer must not execute owner or content persistence.");
        }
    }
}
