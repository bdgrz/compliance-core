using Cntryl.Portia;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Versioning.Models;
using Badger.Features.Workforce.Rules;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Features.AccessControl.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SourceUse.Handlers;
using Badger.Features.Work.Authorizers;
using Badger.Features.Workforce.Events;
using Badger.Features.Workforce.Models;
using Badger.Tests;
namespace Badger.Tests.Features.Workforce.Tests;

public sealed class PersonTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly ActorReference Author = ActorReference.ForMember(Uuid.CreateVersion4(), "Author");
    static readonly DateTimeOffset Now = new(2026, 9, 26, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ShouldReplayIdenticalRecordAndRejectChangedContentGivenRecordedPerson()
    {
        // Arrange
        var person = new PersonRules(TenantId, Uuid.CreateVersion4());
        Assert.True(person.Record(" Ada Lovelace ", " ada@example.com ", Author, Now).IsSuccess);

        // Act
        var replay = person.Record("Ada Lovelace", "ada@example.com", Author, Now);
        var changed = person.Record("Ada King", "ada@example.com", Author, Now);

        // Assert
        Assert.True(replay.IsSuccess);
        Assert.Equal(person.Id, replay.Value.PersonId);
        Assert.Equal(RequestErrorKind.Conflict, Assert.IsType<RequestError>(changed.Error).Kind);
        var recorded = Assert.IsType<PersonRecorded>(
            Assert.Single(person.PendingEvents));
        Assert.Equal("Ada Lovelace", recorded.DisplayName);
        Assert.Equal("ada@example.com", recorded.WorkEmail);
        Assert.Equal(Author, recorded.Actor);
    }

    [Fact]
    public void ShouldRecordRestrictedPersonalContactGivenValidPerson()
    {
        // Arrange
        var person = new PersonRules(TenantId, Uuid.CreateVersion4());
        var contact = new PersonalContactDetails("ada.personal@example.com", "+1 202 555 0147");

        // Act
        var result = person.Record("Ada Lovelace", "ada@example.com", contact, Author, Now);

        // Assert
        Assert.True(result.IsSuccess);
        var recorded = Assert.IsType<PersonRecorded>(
            Assert.Single(person.PendingEvents));
        Assert.Equal(contact, recorded.PersonalContact);
        Assert.Equal(Author, recorded.Actor);
        var changedReplay = person.Record("Ada Lovelace", "ada@example.com",
            new PersonalContactDetails("different@example.com", contact.PersonalPhone), Author, Now);
        Assert.Equal(RequestErrorKind.Conflict,
            Assert.IsType<RequestError>(changedReplay.Error).Kind);
    }

    [Fact]
    public void ShouldAdvanceRevisionAndRejectStaleOrMissingGivenRevise()
    {
        // Arrange
        var person = new PersonRules(TenantId, Uuid.CreateVersion4());
        var missing = new PersonRules(TenantId, Uuid.CreateVersion4());
        var editor = ActorReference.ForMember(Uuid.CreateVersion4(), "Editor");
        Assert.True(person.Record("Ada Lovelace", null, Author, Now).IsSuccess);

        // Act
        var revised = person.Revise(1, "Ada King", "ada@example.com", editor, Now.AddMinutes(1));
        var stale = person.Revise(1, "Stale", null, editor, Now.AddMinutes(2));
        var absent = missing.Revise(1, "Nobody", null, editor, Now);

        // Assert
        Assert.Null(revised);
        Assert.Equal(2, person.Revision);
        Assert.Equal(CommandFailureCode.VersionConflict,
            Assert.IsType<CommandFailure>(stale).Code);
        Assert.Equal(CommandFailureCode.MissingRecord, Assert.IsType<CommandFailure>(absent).Code);
        var ev = Assert.IsType<PersonRevised>(
            person.PendingEvents[1]);
        Assert.Equal(2, ev.Revision);
        Assert.Equal(editor, ev.Actor);
    }

    [Theory]
    [InlineData(" ", null)]
    [InlineData("Ada", "not-an-email")]
    [InlineData("Ada", "@example.com")]
    [InlineData("Ada", "ada@")]
    [InlineData("Ada", "ada lovelace@example.com")]
    public void ShouldRejectBeforeAppendGivenInvalidPerson(string displayName, string? workEmail)
    {
        // Arrange
        var person = new PersonRules(TenantId, Uuid.CreateVersion4());

        // Act
        var result = person.Record(displayName, workEmail, Author, Now);

        // Assert
        Assert.Equal(RequestErrorKind.Validation, Assert.IsType<RequestError>(result.Error).Kind);
        Assert.False(person.IsCreated);
        Assert.Empty(person.PendingEvents);
    }

    [Fact]
    public void ShouldRejectGivenOversizeDisplayName()
    {
        // Arrange
        var person = new PersonRules(TenantId, Uuid.CreateVersion4());

        // Act
        var result = person.Record(new string('a', 201), null, Author, Now);

        // Assert
        Assert.Equal(RequestErrorKind.Validation, Assert.IsType<RequestError>(result.Error).Kind);
    }

    [Fact]
    public void ShouldReturnOriginalRegistrationGivenCreationRetriedAfterLaterFacts()
    {
        // Arrange
        var person = new PersonRules(TenantId, Uuid.CreateVersion4());
        Assert.True(person.Record("Ada Lovelace", "ada@example.com", Author, Now).IsSuccess);
        Assert.Null(person.Revise(1, "Ada King", "ada@example.com", Author, Now.AddMinutes(1)));
        Assert.Null(person.LinkMember(PersonLinks.For(TenantId, Uuid.CreateVersion4()), Author, Now.AddMinutes(2)));

        // Act
        var retry = person.Record("Ada Lovelace", "ada@example.com", Author, Now.AddMinutes(3));
        var changed = person.Record("Ada King", "ada@example.com", Author, Now.AddMinutes(3));

        // Assert
        Assert.True(retry.IsSuccess);
        Assert.Equal(person.Id, retry.Value.PersonId);
        Assert.Equal(RequestErrorKind.Conflict, Assert.IsType<RequestError>(changed.Error).Kind);
        Assert.Equal(2, person.PendingEvents.Count);
        Assert.Equal(3, person.Revision);
    }

    [Fact]
    public void ShouldRestoreRevisionGivenValidHistoryReplay()
    {
        // Arrange
        var source = new PersonRules(TenantId, Uuid.CreateVersion4());
        Assert.True(source.Record("Ada Lovelace", null, Author, Now).IsSuccess);
        Assert.Null(source.Revise(1, "Ada King", "ada@example.com", Author, Now.AddMinutes(1)));
        Assert.Null(source.Revise(2, "Ada K. King", "ada@example.com", Author, Now.AddMinutes(2)));
        var replayed = new PersonRules(TenantId, source.Id);

        // Act
        foreach (var fact in source.PendingEvents)
            replayed.Observe(fact);
        var stale = replayed.Revise(2, "Stale", null, Author, Now.AddMinutes(3));
        var current = replayed.Revise(3, "Ada Byron", null, Author, Now.AddMinutes(3));

        // Assert
        Assert.True(replayed.IsCreated);
        Assert.Equal(CommandFailureCode.VersionConflict, Assert.IsType<CommandFailure>(stale).Code);
        Assert.Null(current);
        Assert.Equal(4, replayed.Revision);
        Assert.Equal("Ada Byron", replayed.Current!.DisplayName);
    }

    [Fact]
    public void ShouldKeepMemberLinkAndPersonalContactGivenRevisionWithoutContact()
    {
        // Arrange
        var person = new PersonRules(TenantId, Uuid.CreateVersion4());
        var contact = new PersonalContactDetails("ada.personal@example.com", "+1 202 555 0147");
        var userId = Uuid.CreateVersion4();
        Assert.True(person.Record("Ada Lovelace", null, contact, Author, Now).IsSuccess);
        Assert.Null(person.LinkMember(PersonLinks.For(TenantId, userId), Author, Now.AddMinutes(1)));

        // Act
        var revised = person.Revise(2, "Ada King", "ada@example.com", Author, Now.AddMinutes(2));

        // Assert
        Assert.Null(revised);
        Assert.Equal(3, person.Revision);
        Assert.Equal(contact, person.Current!.PersonalContact);
        Assert.True(person.Current.IsLinkedTo(userId));
        Assert.Equal("Ada King", person.Current.DisplayName);
    }

    [Fact]
    public void ShouldAppendNothingGivenInvalidLinkOrRevision()
    {
        // Arrange
        var person = new PersonRules(TenantId, Uuid.CreateVersion4());
        Assert.True(person.Record("Ada Lovelace", null, Author, Now).IsSuccess);

        // Act
        var empty = person.LinkMember(PersonLinks.For(TenantId, Uuid.Empty), Author, Now.AddMinutes(1));
        var invalid = person.Revise(1, " ", null, Author, Now.AddMinutes(1));
        var badEmail = person.Revise(1, "Ada", "no-at-sign", Author, Now.AddMinutes(1));

        // Assert
        Assert.Equal(CommandFailureCode.InvalidContent, Assert.IsType<CommandFailure>(empty).Code);
        Assert.Equal(CommandFailureCode.InvalidContent, Assert.IsType<CommandFailure>(invalid).Code);
        Assert.Equal(CommandFailureCode.InvalidContent, Assert.IsType<CommandFailure>(badEmail).Code);
        Assert.Equal(1, person.Revision);
        Assert.Single(person.PendingEvents);
    }

    [Fact]
    public void ShouldNormalizeBlankContactAndAcceptBoundaryNameGivenRecordRetry()
    {
        // Arrange
        var person = new PersonRules(TenantId, Uuid.CreateVersion4());
        var name = new string('a', 200);

        // Act
        var recorded = person.Record(name, "  ", new PersonalContactDetails(" ", null), Author, Now);
        var retry = person.Record(name, null, Author, Now.AddMinutes(1));

        // Assert
        Assert.True(recorded.IsSuccess);
        Assert.True(retry.IsSuccess);
        var fact = Assert.IsType<PersonRecorded>(Assert.Single(person.PendingEvents));
        Assert.Equal(name, fact.DisplayName);
        Assert.Null(fact.WorkEmail);
        Assert.Null(fact.PersonalContact);
    }
}
