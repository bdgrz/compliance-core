using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.Content.Contracts;
using Badger.Features.Kernel.Services;
using Badger.Features.SourceFacts.Services;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Proofs.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Commands;
using Badger.Features.Workforce.Events;
using Badger.Features.Workforce.Models;
using Badger.Features.Workforce.Readers;
using Cntryl.Portia;

namespace Badger.Features.Workforce.Services;

/// <summary>The Member admits uniqueness before the Person records its link; exact committed facts conclude that admission.</summary>
public sealed class PersonMemberLinks(PersonMemberLinkAccess access, IAggregateReader reader, IDomainEventReader events,
    PersonOperations persons, NativeOperationExecutor operations, IImmutableContentStore content,
    ISourceFactResolver sources, TimeProvider clock)
{
    /// <summary>Saves only the Member admission; reactors then apply it to the Person and confirm it on the Member.</summary>
    public async ValueTask<Result<UnitResult>> LinkAsync(IRequestContext<LinkPersonToMember> context, CancellationToken ct)
    {
        var request = context.Request;
        var allowed = await access.RequireAsync(context, request.TenantId, ct).ConfigureAwait(false);
        if (!allowed.IsSuccess)
            return Result<UnitResult>.Failure(allowed.Error);
        if (request.TenantId == Uuid.Empty || request.CommandId == Uuid.Empty || request.PersonId == Uuid.Empty || request.UserId == Uuid.Empty)
            return Invalid();
        var person = await reader.HydrateAsync(new Person(request.TenantId, request.PersonId), ct).ConfigureAwait(false);
        if (!person.IsCreated)
            return Result<UnitResult>.Failure(new RequestError(RequestErrorKind.NotFound, "The person was not found."));
        var target = new Member(request.TenantId, request.UserId);
        var operation = RootOperation.Provenance(request.CommandId, nameof(LinkPersonToMember), target.Stream,
            WorkforceActor.From(context), null, AuthoredIntentDigest.Compute(request), clock.GetUtcNow());
        long generation = 0;
        var accepted = await operations.ExecuteAsync(new NativeOperation<Member>(AcceptedOperationBinding.Of(operation),
            () => new Member(request.TenantId, request.UserId, selectedCommandId: request.CommandId), owner => owner.Acceptance,
            async (owner, token) =>
            {
                if (!owner.IsRegistered || owner.Affiliation == "firm_staff")
                    return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.NotFound,
                        "The tenant workforce member was not found."));
                generation = owner.PersonLinkGeneration;
                return Result<FirstResponseDescriptor>.Success((await NativeContent.FreezeUnitAsync(content,
                    request.TenantId, token).ConfigureAwait(false)).Response);
            }, (owner, frozen) => owner.RequestPersonLink(operation, frozen, request.PersonId, generation)), context, ct).ConfigureAwait(false);
        if (!accepted.IsSuccess)
            return Result<UnitResult>.Failure(accepted.Error);
        var selected = await reader.HydrateAsync(new Member(request.TenantId, request.UserId, selectedCommandId: request.CommandId), ct).ConfigureAwait(false);
        if (selected.Acceptance.SelectedFact is MemberPersonLinkRefused)
            return Result<UnitResult>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The member is already linked or has another pending person admission."));
        return await NativeContent.ResponseAsync<UnitResult>(content, request.TenantId, accepted, ct).ConfigureAwait(false);
    }

    /// <summary>Saves only the Person unlink; the conclusion reactor then releases the Member.</summary>
    public async ValueTask<Result<UnitResult>> UnlinkAsync(IRequestContext<UnlinkPersonFromMember> context, CancellationToken ct)
    {
        var request = context.Request;
        var allowed = await access.RequireAsync(context, request.TenantId, ct).ConfigureAwait(false);
        if (!allowed.IsSuccess)
            return Result<UnitResult>.Failure(allowed.Error);
        if (request.TenantId == Uuid.Empty || request.CommandId == Uuid.Empty || request.PersonId == Uuid.Empty || request.UserId == Uuid.Empty)
            return Invalid();
        var person = await reader.HydrateAsync(new Person(request.TenantId, request.PersonId, request.CommandId), ct).ConfigureAwait(false);
        var link = person.Acceptance.SelectedFact is PersonUnlinkedFromMember prior
            ? prior.Link
            : person.MemberLinks.SingleOrDefault(value => value.UserId == request.UserId);
        if (link is not null && link.UserId == request.UserId)
            return await persons.UnlinkMemberAsync(context, link, ct).ConfigureAwait(false);
        var member = await reader.HydrateAsync(new Member(request.TenantId, request.UserId), ct).ConfigureAwait(false);
        return Result<UnitResult>.Failure(member.PendingPersonId == request.PersonId
            ? new RequestError(RequestErrorKind.Conflict, "The person member link is still being applied. Try again shortly.", true)
            : new RequestError(RequestErrorKind.NotFound, "The person member link was not found."));
    }

    public async ValueTask<Result> ConcludeAsync<T>(IRequestContext<T> context, Uuid tenant, Uuid user,
        DomainEvent fact, bool release, CancellationToken ct) where T : IRequestBase
    {
        var link = fact is PersonLinkedToMember linked ? linked.Link : ((PersonUnlinkedFromMember)fact).Link;
        var personId = fact is PersonLinkedToMember added ? added.Header.PersonId : ((PersonUnlinkedFromMember)fact).Header.PersonId;
        var member = await reader.HydrateAsync(new Member(tenant, user), ct).ConfigureAwait(false);
        // A later exact release/reassignment must never be undone by recovery of an older accepted command.
        if (member.PersonLinkAdmission?.Metadata.EventId != link.AdmissionEventId)
            return Result.Success;
        var command = Uuid.CreateVersion5(fact.Metadata.EventId, release ? "ReleaseMemberPersonLink" : "ConfirmMemberPersonLink");
        var operation = RootOperation.Provenance(command, release ? "ReleaseMemberPersonLink" : "ConfirmMemberPersonLink",
            member.Stream, ((Badger.Features.Workforce.Contracts.IPersonNativeFact)fact).Operation.Actor, null,
            ContentDigest.OfJson(link), ((Badger.Features.Workforce.Contracts.IPersonNativeFact)fact).Operation.AcceptedAt) with
        { RootOperationId = link.LinkId, CausationEventId = fact.Metadata.EventId };
        var stream = new Person(tenant, personId).Stream;
        var confirmation = release ? null : await ProofAsync<PersonLinkedToMember>(stream, fact.Metadata.EventId, ct).ConfigureAwait(false);
        var withdrawal = release ? await ProofAsync<PersonUnlinkedFromMember>(stream, fact.Metadata.EventId, ct).ConfigureAwait(false) : null;
        var accepted = await operations.ExecuteAsync(new NativeOperation<Member>(AcceptedOperationBinding.Of(operation),
            () => new Member(tenant, user, selectedCommandId: command), owner => owner.Acceptance,
            async (_, token) => Result<FirstResponseDescriptor>.Success((await NativeContent.FreezeUnitAsync(content,
                tenant, token).ConfigureAwait(false)).Response),
            (owner, frozen) => release ? owner.ReleasePersonLink(operation, frozen, withdrawal!) :
                owner.ConfirmPersonLink(operation, frozen, confirmation!)), context, ct).ConfigureAwait(false);
        return !accepted.IsSuccess ? Result.Failure(accepted.Error) : accepted.Value is AcceptedAppendResult.Conflict
            ? Result.Failure(AcceptedAppendResult.ConflictError) : Result.Success;
    }

    async Task<VerifiedSourceProof<T>> ProofAsync<T>(EventStreamAddress stream, Uuid eventId, CancellationToken ct) where T : DomainEvent
    {
        await foreach (var record in events.ReadAsync(stream, 0, ct).ConfigureAwait(false))
        {
            if (record.Event.Metadata.EventId != eventId)
                continue;
            var (proof, _, _) = await SourceFactProofs.BuildAsync<T>(sources, content, stream.Realm,
                NativeFactReference.Of(stream, record.Event), record.ResourceOffset, ct).ConfigureAwait(false);
            return await sources.VerifyAsync(proof, ct).ConfigureAwait(false);
        }
        throw new SourceFactVerificationException("The exact committed member-link source is not visible yet.");
    }

    static Result<UnitResult> Invalid() => Result<UnitResult>.Failure(new RequestError(RequestErrorKind.Validation,
        "A member link requires tenant, person, user and command identities."));
}
