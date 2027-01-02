using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Kernel.Services;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Commands;
using Badger.Features.Workforce.Events;
using Badger.Features.Workforce.Readers;
using Badger.Features.Workforce.Services;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;

namespace Badger.Tests.Features.Workforce.Tests;

[Trait("Category", "CassieIntegration")]
public sealed class PersonMemberLinkNativeTests
{
    [Fact]
    public async Task ShouldRetainManyAdmittedMembersGivenNativePersonAppendAndReconstruction()
    {
        // Arrange
        await using var fixture = await AttestWorkforceManagementWallTests.Fixture.CreateAsync();
        var first = await AdmissionAsync(fixture);
        var second = await AdmissionAsync(fixture);

        // Act
        Assert.True((await LinkAsync(fixture, first)).IsSuccess);
        Assert.True((await LinkAsync(fixture, second)).IsSuccess);
        await using var scope = fixture.Provider.CreateAsyncScope();
        var snapshot = await scope.ServiceProvider.GetRequiredService<PersonReader>().ReadAsync(fixture.TenantId, fixture.PersonId, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(3, snapshot.View!.Revision);
        Assert.Equal(2, snapshot.View.MemberLinks!.Count);
        Assert.Contains(snapshot.View.MemberLinks, value => value.MemberId == first.Facts.MemberId);
        Assert.Contains(snapshot.View.MemberLinks, value => value.MemberId == second.Facts.MemberId);
        Assert.Equal("Ada", snapshot.View.DisplayName);
    }

    [Fact]
    public async Task ShouldReturnOriginalWithoutNewFactGivenAdmittedLinkReplayed()
    {
        // Arrange
        await using var fixture = await AttestWorkforceManagementWallTests.Fixture.CreateAsync();
        var admission = await AdmissionAsync(fixture);
        Assert.True((await LinkAsync(fixture, admission)).IsSuccess);
        var before = await PersonFactsAsync(fixture);

        // Act
        var result = await LinkAsync(fixture, admission);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(before, await PersonFactsAsync(fixture));
    }

    [Fact]
    public async Task ShouldRetainOtherLinkGivenOneAdmittedMemberUnlinked()
    {
        // Arrange
        await using var fixture = await AttestWorkforceManagementWallTests.Fixture.CreateAsync();
        var first = await AdmissionAsync(fixture);
        var second = await AdmissionAsync(fixture);
        Assert.True((await LinkAsync(fixture, first)).IsSuccess);
        Assert.True((await LinkAsync(fixture, second)).IsSuccess);
        await using var scope = fixture.Provider.CreateAsyncScope();
        var operations = scope.ServiceProvider.GetRequiredService<PersonOperations>();
        var before = await scope.ServiceProvider.GetRequiredService<PersonReader>().ReadAsync(fixture.TenantId, fixture.PersonId, TestContext.Current.CancellationToken);
        var link = before.View!.MemberLinks!.Single(value => value.MemberId == first.Facts.MemberId);
        var request = new UnlinkPersonFromMember(Uuid.CreateVersion4(), fixture.TenantId, fixture.PersonId, first.Facts.UserId);

        // Act
        var result = await operations.UnlinkMemberAsync(Context(fixture, request), link, CancellationToken.None);
        var actual = await scope.ServiceProvider.GetRequiredService<PersonReader>().ReadAsync(fixture.TenantId, fixture.PersonId, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(second.Facts.MemberId, Assert.Single(actual.View!.MemberLinks!).MemberId);
        Assert.IsType<PersonUnlinkedFromMember>((await PersonFactsAsync(fixture))[^1]);
    }

    [Fact]
    public async Task ShouldKeepMemberLinkGivenLaterNamedDetailsChange()
    {
        // Arrange
        await using var fixture = await AttestWorkforceManagementWallTests.Fixture.CreateAsync();
        var admission = await AdmissionAsync(fixture);
        Assert.True((await LinkAsync(fixture, admission)).IsSuccess);

        // Act
        var changed = await fixture.BusAsync(new ChangePersonDetails(Uuid.CreateVersion4(), fixture.TenantId,
            fixture.PersonId, 2, "Ada King", "ada@example.com"));
        await using var scope = fixture.Provider.CreateAsyncScope();
        var snapshot = await scope.ServiceProvider.GetRequiredService<PersonReader>().ReadAsync(fixture.TenantId,
            fixture.PersonId, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(changed.IsSuccess, changed.Error?.Message);
        Assert.Equal("Ada King", snapshot.View!.DisplayName);
        Assert.Equal(admission.Facts.MemberId, Assert.Single(snapshot.View.MemberLinks!).MemberId);
    }

    static async Task<VerifiedSourceProof<MemberPersonLinkAdmitted>> AdmissionAsync(AttestWorkforceManagementWallTests.Fixture fixture)
    {
        var user = Uuid.CreateVersion4();
        var member = new Member(fixture.TenantId, user);
        await ProgramManagementServices.SeedAsync(fixture.Provider, member, owner => owner.Register());
        var command = Uuid.CreateVersion4();
        var request = new LinkPersonToMember(command, fixture.TenantId, fixture.PersonId, user);
        var operation = RootOperation.Provenance(command, nameof(LinkPersonToMember), member.Stream,
            ActorReference.ForMember(RbacIds.Member(fixture.TenantId, fixture.UserId), "Client author"), null,
            AuthoredIntentDigest.Compute(request), DateTimeOffset.UtcNow);
        await ProgramManagementServices.SeedAsync(fixture.Provider, new Member(fixture.TenantId, user, selectedCommandId: command),
            owner => owner.RequestPersonLink(operation, NativeFacts.Ref(), fixture.PersonId, 0));
        await using var scope = fixture.Provider.CreateAsyncScope();
        await foreach (var record in scope.ServiceProvider.GetRequiredService<IDomainEventReader>().ReadAsync(member.Stream, 0))
        {
            if (record.Event is MemberPersonLinkAdmitted admitted)
                return new VerifiedSourceProof<MemberPersonLinkAdmitted>(member.Stream, admitted.Metadata.EventId,
                    record.ResourceOffset, admitted.Metadata.AggregateVersion, ContentDigest.OfJson(admitted), admitted, 1, 1);
        }
        throw new InvalidOperationException("The admitted Member source was not committed.");
    }

    static async Task<Result<UnitResult>> LinkAsync(AttestWorkforceManagementWallTests.Fixture fixture,
        VerifiedSourceProof<MemberPersonLinkAdmitted> admission)
    {
        await using var scope = fixture.Provider.CreateAsyncScope();
        var request = new LinkPersonToMember(admission.Facts.LinkId, fixture.TenantId, fixture.PersonId, admission.Facts.UserId);
        return await scope.ServiceProvider.GetRequiredService<PersonOperations>().ApplyMemberLinkAsync(Context(fixture, request),
            admission, CancellationToken.None);
    }

    static RequestContext<T> Context<T>(AttestWorkforceManagementWallTests.Fixture fixture, T request) where T : IRequestBase =>
        new(request, ProgramManagementServices.Actor(fixture.UserId));

    static async Task<IReadOnlyList<DomainEvent>> PersonFactsAsync(AttestWorkforceManagementWallTests.Fixture fixture)
    {
        await using var scope = fixture.Provider.CreateAsyncScope();
        var facts = new List<DomainEvent>();
        await foreach (var record in scope.ServiceProvider.GetRequiredService<IDomainEventReader>()
                           .ReadAsync(new Person(fixture.TenantId, fixture.PersonId).Stream, 0))
            facts.Add(record.Event);
        return facts;
    }
}
