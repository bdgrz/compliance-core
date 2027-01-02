using Badger.Features.AccessControl.Services;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Commands;
using Badger.Features.Workforce.Events;
using Badger.Features.Workforce.Rules;
using Badger.Tests.Features.AccessControl.Tests;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Badger.Tests.Features.Workforce.Tests;

public sealed class PersonMemberLinkProcessTests
{
    [Fact]
    public async Task ShouldRecordOnlyMemberAdmissionGivenLinkRequested()
    {
        // Arrange
        await using var host = await Host.CreateAsync();
        var person = await host.FactsAsync(host.PersonStream);

        // Act
        var result = await host.Process.RequestLinkAsync(host.Link(), ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.IsType<MemberPersonLinkAdmitted>((await host.FactsAsync(host.MemberStream))[^1]);
        Assert.Equal(person.Count, (await host.FactsAsync(host.PersonStream)).Count);
    }

    [Fact]
    public async Task ShouldConfirmMemberGivenAdmissionAppliedToPerson()
    {
        // Arrange
        await using var host = await Host.CreateAsync();

        // Act
        await host.Process.CompleteLinkAsync(host.Tenant, host.PersonId, host.User, TestContext.Current.CancellationToken);

        // Assert
        Assert.True((await host.PersonAsync()).IsLinkedTo(host.User));
        var member = await host.MemberAsync();
        Assert.Equal((Uuid?)host.PersonId, member.LinkedPersonId);
        Assert.Null(member.PendingPersonId);
    }

    [Theory]
    [InlineData("guest", true, true, true)]
    [InlineData("client_personnel", false, true, true)]
    [InlineData("client_personnel", true, false, true)]
    [InlineData("client_personnel", true, true, false)]
    public async Task ShouldRefuseLinkAndUnlinkWithoutFactGivenActorIsNotCurrentOrgAdmin(string affiliation,
        bool currentEpisode, bool roleAssigned, bool permitted)
    {
        // Arrange
        await using var host = await Host.CreateAsync();
        await host.Process.CompleteLinkAsync(host.Tenant, host.PersonId, host.User, TestContext.Current.CancellationToken);
        var other = await host.RegisterMemberAsync();
        var process = host.Open(new LinkAdministrator(host.Tenant, affiliation, currentEpisode, roleAssigned)
        {
            Allowed = permitted,
        });
        var person = await host.FactsAsync(host.PersonStream);
        var member = await host.FactsAsync(new Member(host.Tenant, other).Stream);

        // Act
        var link = await process.RequestLinkAsync(host.Link() with { UserId = other }, ct: TestContext.Current.CancellationToken);
        var unlink = await process.RequestUnlinkAsync(host.Unlink(), ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, link.Error?.Kind);
        Assert.Equal(RequestErrorKind.Forbidden, unlink.Error?.Kind);
        Assert.Equal(person.Count, (await host.FactsAsync(host.PersonStream)).Count);
        Assert.Equal(member.Count, (await host.FactsAsync(new Member(host.Tenant, other).Stream)).Count);
    }

    [Fact]
    public async Task ShouldRefuseLinkWithoutFactGivenAdministratorOfAnotherTenantOrSystemActor()
    {
        // Arrange
        await using var host = await Host.CreateAsync();
        var before = await host.FactsAsync(host.MemberStream);
        var foreign = host.Open(new LinkAdministrator(Uuid.CreateVersion4()));

        // Act
        var otherTenant = await foreign.RequestLinkAsync(host.Link(), ct: TestContext.Current.CancellationToken);
        var system = await host.Process.RequestLinkAsync(host.Link(), RequestActor.System, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, otherTenant.Error?.Kind);
        Assert.Equal(RequestErrorKind.Forbidden, system.Error?.Kind);
        Assert.Equal(before.Count, (await host.FactsAsync(host.MemberStream)).Count);
    }

    [Theory]
    [InlineData("person")]
    [InlineData("member")]
    [InlineData("firm_staff")]
    public async Task ShouldReturnNotFoundWithoutFactGivenMissingPersonOrWorkforceMember(string missing)
    {
        // Arrange
        await using var host = await Host.CreateAsync();
        var user = missing switch
        {
            "member" => Uuid.CreateVersion4(),
            "firm_staff" => await host.RegisterMemberAsync("firm_staff"),
            _ => host.User,
        };
        var request = host.Link() with
        {
            UserId = user,
            PersonId = missing == "person" ? Uuid.CreateVersion4() : host.PersonId,
        };
        var before = await host.FactsAsync(new Member(host.Tenant, user).Stream);

        // Act
        var result = await host.Process.RequestLinkAsync(request, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, result.Error?.Kind);
        Assert.Equal(before.Count, (await host.FactsAsync(new Member(host.Tenant, user).Stream)).Count);
    }

    [Fact]
    public async Task ShouldReturnOriginalWithoutNewFactGivenExactLinkRetryAfterCompletion()
    {
        // Arrange
        await using var host = await Host.CreateAsync();
        var request = host.Link();
        Assert.True((await host.Process.RequestLinkAsync(request, ct: TestContext.Current.CancellationToken)).IsSuccess);
        Assert.True((await host.Process.ApplyAsync(host.Tenant, host.User, request.CommandId, TestContext.Current.CancellationToken)).IsSuccess);
        Assert.True((await host.Process.ConcludeAsync<PersonLinkedToMember>(host.Tenant, host.PersonId, request.CommandId,
            TestContext.Current.CancellationToken)).IsSuccess);
        var member = await host.FactsAsync(host.MemberStream);
        var person = await host.FactsAsync(host.PersonStream);

        // Act
        var retry = await host.Process.RequestLinkAsync(request, ct: TestContext.Current.CancellationToken);
        var applied = await host.Process.ApplyAsync(host.Tenant, host.User, request.CommandId, TestContext.Current.CancellationToken);
        var concluded = await host.Process.ConcludeAsync<PersonLinkedToMember>(host.Tenant, host.PersonId, request.CommandId,
            TestContext.Current.CancellationToken);

        // Assert
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.True(applied.IsSuccess, applied.Error?.Message);
        Assert.True(concluded.IsSuccess, concluded.Error?.Message);
        Assert.Equal(member.Count, (await host.FactsAsync(host.MemberStream)).Count);
        Assert.Equal(person.Count, (await host.FactsAsync(host.PersonStream)).Count);
    }

    [Fact]
    public async Task ShouldConflictWithoutFactGivenLinkCommandReusedForAnotherPerson()
    {
        // Arrange
        await using var host = await Host.CreateAsync();
        var request = host.Link();
        Assert.True((await host.Process.RequestLinkAsync(request, ct: TestContext.Current.CancellationToken)).IsSuccess);
        var other = await host.RecordPersonAsync();
        var before = await host.FactsAsync(host.MemberStream);

        // Act
        var result = await host.Process.RequestLinkAsync(request with { PersonId = other }, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal(before.Count, (await host.FactsAsync(host.MemberStream)).Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRefuseSecondPersonGivenMemberPendingOrLinked(bool completed)
    {
        // Arrange
        await using var host = await Host.CreateAsync();
        if (completed)
            await host.Process.CompleteLinkAsync(host.Tenant, host.PersonId, host.User, TestContext.Current.CancellationToken);
        else
            Assert.True((await host.Process.RequestLinkAsync(host.Link(), ct: TestContext.Current.CancellationToken)).IsSuccess);
        var other = await host.RecordPersonAsync();

        // Act
        var result = await host.Process.RequestLinkAsync(host.Link() with { PersonId = other }, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Single(await host.FactsAsync(host.MemberStream), fact => fact is MemberPersonLinkAdmitted);
        Assert.Single(await host.FactsAsync(new Person(host.Tenant, other).Stream));
    }

    [Fact]
    public async Task ShouldAskForRetryThenReleaseGivenUnlinkWhileAdmissionIsPending()
    {
        // Arrange
        await using var host = await Host.CreateAsync();
        var link = host.Link();
        var unlink = host.Unlink();
        Assert.True((await host.Process.RequestLinkAsync(link, ct: TestContext.Current.CancellationToken)).IsSuccess);

        // Act
        var early = await host.Process.RequestUnlinkAsync(unlink, ct: TestContext.Current.CancellationToken);
        var applied = await host.Process.ApplyAsync(host.Tenant, host.User, link.CommandId, TestContext.Current.CancellationToken);
        var unlinked = await host.Process.RequestUnlinkAsync(unlink, ct: TestContext.Current.CancellationToken);
        var released = await host.Process.ConcludeAsync<PersonUnlinkedFromMember>(host.Tenant, host.PersonId,
            unlink.CommandId, TestContext.Current.CancellationToken);
        var retry = await host.Process.RequestUnlinkAsync(unlink, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, early.Error?.Kind);
        Assert.True(early.Error!.IsTransient);
        Assert.True(applied.IsSuccess, applied.Error?.Message);
        Assert.True(unlinked.IsSuccess, unlinked.Error?.Message);
        Assert.True(released.IsSuccess, released.Error?.Message);
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.False((await host.PersonAsync()).IsLinkedTo(host.User));
        Assert.Single(await host.FactsAsync(host.PersonStream), fact => fact is PersonUnlinkedFromMember);
        var member = await host.MemberAsync();
        Assert.Null(member.LinkedPersonId);
        Assert.Null(member.PendingPersonId);
    }

    [Fact]
    public async Task ShouldReturnNotFoundWithoutFactGivenUnlinkOfUnlinkedMember()
    {
        // Arrange
        await using var host = await Host.CreateAsync();

        // Act
        var result = await host.Process.RequestUnlinkAsync(host.Unlink(), ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, result.Error?.Kind);
        Assert.Single(await host.FactsAsync(host.PersonStream));
    }

    [Fact]
    public async Task ShouldKeepReassignmentGivenOlderConclusionsDeliveredAgain()
    {
        // Arrange
        await using var host = await Host.CreateAsync();
        var first = host.Link();
        var unlink = host.Unlink();
        Assert.True((await host.Process.RequestLinkAsync(first, ct: TestContext.Current.CancellationToken)).IsSuccess);
        Assert.True((await host.Process.ApplyAsync(host.Tenant, host.User, first.CommandId, TestContext.Current.CancellationToken)).IsSuccess);
        Assert.True((await host.Process.RequestUnlinkAsync(unlink, ct: TestContext.Current.CancellationToken)).IsSuccess);
        Assert.True((await host.Process.ConcludeAsync<PersonUnlinkedFromMember>(host.Tenant, host.PersonId, unlink.CommandId,
            TestContext.Current.CancellationToken)).IsSuccess);
        var other = await host.RecordPersonAsync();
        await host.Process.CompleteLinkAsync(host.Tenant, other, host.User, TestContext.Current.CancellationToken);
        var before = await host.FactsAsync(host.MemberStream);

        // Act
        var applied = await host.Process.ApplyAsync(host.Tenant, host.User, first.CommandId, TestContext.Current.CancellationToken);
        var confirmed = await host.Process.ConcludeAsync<PersonLinkedToMember>(host.Tenant, host.PersonId, first.CommandId,
            TestContext.Current.CancellationToken);
        var released = await host.Process.ConcludeAsync<PersonUnlinkedFromMember>(host.Tenant, host.PersonId, unlink.CommandId,
            TestContext.Current.CancellationToken);

        // Assert
        Assert.True(applied.IsSuccess, applied.Error?.Message);
        Assert.True(confirmed.IsSuccess, confirmed.Error?.Message);
        Assert.True(released.IsSuccess, released.Error?.Message);
        Assert.Equal(before.Count, (await host.FactsAsync(host.MemberStream)).Count);
        Assert.Equal((Uuid?)other, (await host.MemberAsync()).LinkedPersonId);
        Assert.False((await host.PersonAsync()).IsLinkedTo(host.User));
    }

    [Fact]
    public async Task ShouldRefuseInternalCommandsWithoutFactGivenUserActorOrUnderivedCommandId()
    {
        // Arrange
        await using var host = await Host.CreateAsync();
        var link = host.Link();
        Assert.True((await host.Process.RequestLinkAsync(link, ct: TestContext.Current.CancellationToken)).IsSuccess);
        var admission = await host.Process.FindAsync<MemberPersonLinkAdmitted>(host.MemberStream,
            fact => fact.LinkId == link.CommandId, TestContext.Current.CancellationToken);
        var source = NativeFactReference.Of(admission.Stream, admission.Event);
        var apply = new ApplyPersonMemberLink(Uuid.CreateVersion5(admission.Event.Metadata.EventId, nameof(ApplyPersonMemberLink)),
            host.Tenant, host.PersonId, source, admission.ResourceOffset);
        var conclude = new ConcludeMemberPersonLink(Uuid.CreateVersion5(admission.Event.Metadata.EventId,
            nameof(ConcludeMemberPersonLink)), host.Tenant, source, admission.ResourceOffset, false);
        var before = await host.FactsAsync(host.MemberStream);

        // Act
        Result[] refused =
        [
            await host.Process.ApplyAsync(apply, host.Administrator.Actor, TestContext.Current.CancellationToken),
            await host.Process.ApplyAsync(apply with { CommandId = Uuid.CreateVersion4() }, RequestActor.System,
                TestContext.Current.CancellationToken),
            await host.Process.ApplyAsync(apply with { PersonId = Uuid.CreateVersion4() }, RequestActor.System,
                TestContext.Current.CancellationToken),
            await host.Process.ConcludeAsync(conclude, host.Administrator.Actor, TestContext.Current.CancellationToken),
            await host.Process.ConcludeAsync(conclude with { CommandId = Uuid.CreateVersion4() }, RequestActor.System,
                TestContext.Current.CancellationToken),
        ];

        // Assert
        Assert.All(refused, result => Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind));
        Assert.Equal(before.Count, (await host.FactsAsync(host.MemberStream)).Count);
        Assert.Single(await host.FactsAsync(host.PersonStream));
    }

    [Fact]
    public async Task ShouldSendSameStableCommandGivenAdmissionDeliveredTwice()
    {
        // Arrange
        await using var host = await Host.CreateAsync();
        var link = host.Link();
        Assert.True((await host.Process.RequestLinkAsync(link, ct: TestContext.Current.CancellationToken)).IsSuccess);
        var record = await host.Process.FindAsync<MemberPersonLinkAdmitted>(host.MemberStream,
            fact => fact.LinkId == link.CommandId, TestContext.Current.CancellationToken);
        var scenario = new ReactorScenario(new TenantId(host.Tenant.ToString()));
        var reactor = new Badger.Features.Workforce.Reactors.PersonMemberLinkAdmissionReactor(TypedReactionBus.For(scenario));

        // Act
        var first = await reactor.HandleAsync(AdministratorTransitionHost.ReactionOf<MemberPersonLinkAdmitted>(record),
            TestContext.Current.CancellationToken);
        var second = await reactor.HandleAsync(AdministratorTransitionHost.ReactionOf<MemberPersonLinkAdmitted>(record),
            TestContext.Current.CancellationToken);

        // Assert
        Assert.True(first.IsSuccess && second.IsSuccess);
        var expected = new ApplyPersonMemberLink(Uuid.CreateVersion5(record.Event.Metadata.EventId,
            nameof(ApplyPersonMemberLink)), host.Tenant, host.PersonId, NativeFactReference.Of(record.Stream, record.Event),
            record.ResourceOffset);
        Assert.Equal([expected, expected], TypedReactionBus.Sent(scenario));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldReturnRefusalGivenReceiverRefusesMemberConclusion(bool released)
    {
        // Arrange
        await using var host = await Host.CreateAsync();
        var link = host.Link();
        var unlink = host.Unlink();
        Assert.True((await host.Process.RequestLinkAsync(link, ct: TestContext.Current.CancellationToken)).IsSuccess);
        Assert.True((await host.Process.ApplyAsync(host.Tenant, host.User, link.CommandId, TestContext.Current.CancellationToken)).IsSuccess);
        Assert.True((await host.Process.RequestUnlinkAsync(unlink, ct: TestContext.Current.CancellationToken)).IsSuccess);
        var scenario = new ReactorScenario(new TenantId(host.Tenant.ToString()));
        var error = new RequestError(RequestErrorKind.Conflict, "The member append was refused.", true);
        TypedReactionBus.FailWith<ConcludeMemberPersonLink>(scenario, error);
        var reactor = new Badger.Features.Workforce.Reactors.PersonMemberLinkConclusionReactor(TypedReactionBus.For(scenario));

        // Act
        var result = released
            ? await reactor.HandleAsync(AdministratorTransitionHost.ReactionOf<PersonUnlinkedFromMember>(
                await host.Process.FindAsync<PersonUnlinkedFromMember>(host.PersonStream, static _ => true,
                    TestContext.Current.CancellationToken)), TestContext.Current.CancellationToken)
            : await reactor.HandleAsync(AdministratorTransitionHost.ReactionOf<PersonLinkedToMember>(
                await host.Process.FindAsync<PersonLinkedToMember>(host.PersonStream, static _ => true,
                    TestContext.Current.CancellationToken)), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(error, result.Error);
        Assert.Equal(released, Assert.IsType<ConcludeMemberPersonLink>(Assert.Single(TypedReactionBus.Sent(scenario))).Released);
    }

    sealed class Host : IAsyncDisposable
    {
        readonly ServiceProvider _provider;
        readonly AsyncServiceScope _scope;

        Host()
        {
            _provider = ProgramManagementServices.Build(new RecordingPermissionAuthorizer(allowed: true), static _ => { });
            _scope = _provider.CreateAsyncScope();
            Administrator = new LinkAdministrator(Tenant);
            Process = Open(Administrator);
        }

        public Uuid Tenant { get; } = Uuid.CreateVersion4();
        public Uuid PersonId { get; private set; }
        public Uuid User { get; private set; }
        public LinkAdministrator Administrator { get; }
        public PersonLinkProcess Process { get; }
        public EventStreamAddress PersonStream => new Person(Tenant, PersonId).Stream;
        public EventStreamAddress MemberStream => new Member(Tenant, User).Stream;

        public static async Task<Host> CreateAsync()
        {
            var host = new Host();
            host.PersonId = await host.RecordPersonAsync();
            host.User = await host.RegisterMemberAsync();
            return host;
        }

        public PersonLinkProcess Open(LinkAdministrator administrator) =>
            PersonLinkProcess.Open(_scope.ServiceProvider, Tenant, administrator);

        public LinkPersonToMember Link() => new(Uuid.CreateVersion4(), Tenant, PersonId, User);

        public UnlinkPersonFromMember Unlink() => new(Uuid.CreateVersion4(), Tenant, PersonId, User);

        public async Task<Uuid> RecordPersonAsync()
        {
            var person = Uuid.CreateVersion4();
            await ProgramManagementServices.SeedAsync(_provider, new PersonRules(Tenant, person), rules =>
                rules.Record("Ada", null, ActorReference.ForMember(RbacIds.Member(Tenant, Administrator.UserId), "Admin"),
                    DateTimeOffset.UtcNow));
            return person;
        }

        public async Task<Uuid> RegisterMemberAsync(string affiliation = "client_personnel")
        {
            var user = Uuid.CreateVersion4();
            await ProgramManagementServices.SeedAsync(_provider, new Member(Tenant, user), member => member.Register(affiliation));
            return user;
        }

        public Task<Person> PersonAsync() => ProgramManagementServices.HydrateAsync(_provider, new Person(Tenant, PersonId));

        public Task<Member> MemberAsync() => ProgramManagementServices.HydrateAsync(_provider, new Member(Tenant, User));

        public async Task<IReadOnlyList<DomainEvent>> FactsAsync(EventStreamAddress stream)
        {
            var facts = new List<DomainEvent>();
            await foreach (var record in _scope.ServiceProvider.GetRequiredService<IDomainEventReader>()
                               .ReadAsync(stream, 0, TestContext.Current.CancellationToken))
                facts.Add(record.Event);
            return facts;
        }

        public async ValueTask DisposeAsync()
        {
            await _scope.DisposeAsync();
            await _provider.DisposeAsync();
        }
    }
}
