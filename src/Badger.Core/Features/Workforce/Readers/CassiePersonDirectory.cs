using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Workforce.Events;
using Badger.Features.Workforce.Models;
using Badger.Features.Workforce.Projections;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Workforce.Contracts;
using Badger.Features.AccessControl.Aggregates;

namespace Badger.Features.Workforce.Readers;

sealed class CassiePersonDirectory(CassieProjectionDatabase database, PersonReader? people = null, IAggregateReader? members = null)
    : CassieWorkforceRepository(database, "PersonDirectoryV2", "people"),
        IPersonDirectoryReader, IPersonDirectoryProjection, IPersonMemberDisplayReader
{
    public const string ManualSource = "manual";

    public async ValueTask<string?> ReadAsync(Uuid tenantId, Uuid userId, CancellationToken ct = default)
    {
        if (tenantId == Uuid.Empty || userId == Uuid.Empty)
            return null;
        if (members is null)
            throw new InvalidOperationException("A member display name requires the authoritative member reader.");
        var member = await members.HydrateAsync(new Member(tenantId, userId), ct).ConfigureAwait(false);
        if (member.LinkedPersonId is not { } personId)
            return null;
        var person = await GetAsync(tenantId, personId, ct).ConfigureAwait(false);
        return person?.MemberLinks?.Any(value => value.UserId == userId && value.MemberId == member.Id &&
            value.Generation == member.PersonLinkGeneration) == true ? person.DisplayName : null;
    }

    public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
        CancellationToken ct = default) =>
        base.LoadCheckpointAsync(new CheckpointIdentity("PersonDirectoryV2",
            EventStreamPattern.ForPattern(tenantId.ToString(), "people")), ct);

    public async ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default)
    {
        switch (domainEvent)
        {
            case IPersonNativeFact native:
                if (people is null)
                    throw new InvalidOperationException("Native person projection requires its verified historical source reader.");
                var actual = await people.ReadFactAsync(domainEvent, ct).ConfigureAwait(false);
                // The directory is bounded discovery. Authorized detail reads load private values from the verified owner body.
                var verified = actual with { PersonalContact = null, RestrictedFieldsRedacted = true };
                var prior = await FindPersonAsync(verified.PersonId, ct).ConfigureAwait(false);
                if (prior is null)
                {
                    if (domainEvent is not PersonRegistrationRecorded || verified.Revision != 1)
                        throw new InvalidOperationException("A native person revision cannot project before its creation.");
                    await InsertPersonAsync(verified, ct).ConfigureAwait(false);
                }
                else
                {
                    if (prior.PersonId != verified.PersonId || prior.TenantId != verified.TenantId ||
                        verified.Revision != prior.Revision + (native.Changed ? 1 : 0) ||
                        !native.Changed && (prior with { PersonalContact = null, RestrictedFieldsRedacted = true }) != verified)
                        throw new InvalidOperationException("A native person projection requires its exact preceding revision.");
                    if (prior != verified)
                        await ReplacePersonAsync(verified, ct).ConfigureAwait(false);
                }
                break;
            case PersonRecorded recorded:
                await InsertPersonAsync(new PersonView(recorded.TenantId, recorded.PersonId, 1,
                        recorded.DisplayName, recorded.WorkEmail, ManualSource,
                        recorded.Actor, recorded.ChangedAt, PersonalContact: recorded.PersonalContact), ct).ConfigureAwait(false);
                break;
            case PersonRevised revised:
                var current = await FindPersonAsync(revised.PersonId, ct).ConfigureAwait(false);
                if (current is null || current.TenantId != revised.TenantId ||
                    current.Revision + 1 != revised.Revision)
                    throw new InvalidOperationException(
                        "A person revision cannot project before its predecessor.");
                await ReplacePersonAsync(current with
                {
                    Revision = revised.Revision,
                    DisplayName = revised.DisplayName,
                    WorkEmail = revised.WorkEmail,
                    PersonalContact = revised.PersonalContact,
                    LastChangedBy = revised.Actor,
                    LastChangedAt = revised.ChangedAt,
                }, ct).ConfigureAwait(false);
                break;
        }
    }

    public async ValueTask<PersonView?> GetAsync(Uuid tenantId, Uuid personId, CancellationToken ct = default)
    {
        var view = await ReadRowAsync("workforce_people", tenantId, personId,
            ComplianceCoreJsonContext.Default.PersonView, ct).ConfigureAwait(false);
        return view?.TenantId == tenantId ? view : null;
    }

    public ValueTask<Page<PersonView>> ListAsync(Uuid tenantId, int limit,
        string? cursor, CancellationToken ct = default) =>
        ReadPageAsync("workforce_people", tenantId, ComplianceCoreJsonContext.Default.PersonView, limit, cursor, "all", ct);

    ValueTask<PersonView?> FindPersonAsync(Uuid id, CancellationToken ct) =>
        FindCurrentAsync("workforce_people", id, ComplianceCoreJsonContext.Default.PersonView, ct);

    ValueTask InsertPersonAsync(PersonView row, CancellationToken ct) =>
        InsertRowAsync("workforce_people", row.TenantId, row.PersonId, row,
            ComplianceCoreJsonContext.Default.PersonView, ct, ("sort_key", row.DisplayName.ToUpperInvariant()));

    ValueTask ReplacePersonAsync(PersonView row, CancellationToken ct) =>
        ReplaceRowAsync("workforce_people", row.TenantId, row.PersonId, row,
            ComplianceCoreJsonContext.Default.PersonView, ct, ("sort_key", row.DisplayName.ToUpperInvariant()));
}
