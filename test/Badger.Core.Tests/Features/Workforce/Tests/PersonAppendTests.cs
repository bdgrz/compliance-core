using Badger.Execution.Persistence;
using Badger.Features.AccessControl.Models;
using Badger.Features.Content.Persistence;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Commands;
using Badger.Features.Workforce.Events;
using Badger.Features.Workforce.Projections;
using Badger.Features.Workforce.Services;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;

namespace Badger.Tests.Features.Workforce.Tests;

/// <summary>The native append of a person refuses a prepared change that is not this person's own root operation.</summary>
public sealed class PersonAppendTests
{
    [Theory]
    [InlineData("own", true)]
    [InlineData("owner", false)]
    [InlineData("first_owner", false)]
    [InlineData("affected_owner", false)]
    public async Task ShouldRecordOnlyItsOwnRootOperationGivenPreparedRegistration(string variant, bool accepted)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var content = new FitzKvImmutableContentStore(new PersistenceKvClient(new InMemoryKvClient()));
        var tenant = Uuid.CreateVersion4();
        var personId = Uuid.CreateVersion4();
        var owner = new Person(tenant, personId, personId);
        var scenario = new AggregateScenario<Person>(owner);
        var other = new Person(tenant, Uuid.CreateVersion4());
        var actor = ActorReference.ForMember(Uuid.CreateVersion4(), "Author");
        var own = RootOperation.Provenance(personId, nameof(RecordPerson), owner.Stream, actor, null,
            new string('b', 64), NativeFacts.Now) with
        { FirstOwner = owner.Stream };
        var snapshot = new PersonReadSnapshot(owner, null);
        var rules = snapshot.Rules;
        Assert.True(rules.Record("Grace", null, null, actor, NativeFacts.Now).IsSuccess);
        var prepared = await PersonContent.FreezeAsync(content, snapshot, rules, own, ct);
        var frozen = await FirstResponses.FreezeAsync(content, owner.Stream.Realm, prepared.Response, ct);
        var operation = variant switch
        {
            "owner" => own with { Owner = other.Stream },
            "first_owner" => own with { FirstOwner = other.Stream },
            "affected_owner" => own with { AffectedOwner = other.Stream },
            _ => own,
        };

        // Act
        var result = owner.Append(prepared, operation, frozen);

        // Assert
        Assert.Equal(accepted, result.IsSuccess);
        Assert.Equal(accepted, owner.IsCreated);
        if (accepted)
            Assert.IsType<PersonRegistrationRecorded>(Assert.Single(scenario.PendingEvents));
        else
        {
            Assert.Equal(RequestErrorKind.Validation, result.Error?.Kind);
            Assert.Empty(scenario.PendingEvents);
        }
    }
}
