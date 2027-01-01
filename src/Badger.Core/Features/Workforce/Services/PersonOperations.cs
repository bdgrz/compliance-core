using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Models;
using Badger.Features.Versioning.Services;
using Badger.Features.Workforce.Contracts;
using Badger.Features.Workforce.Models;
using Badger.Features.Workforce.Rules;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Proofs.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Commands;
using Badger.Features.Workforce.Readers;
using Badger.Features.AccessControl.Events;
namespace Badger.Features.Workforce.Services;

/// <summary>All three identified producers share native acceptance before fresh values, canonical correlation or candidate publication.</summary>
public sealed class PersonOperations(NativeOperationExecutor operations, PersonReader people,
    IAggregateReader reader, IImmutableContentStore content, TimeProvider clock)
{
    public async ValueTask<Result<PersonRegistration>> RecordAsync(IRequestContext<RecordPerson> context, CancellationToken ct)
    {
        var request = context.Request;
        var accepted = await ExecuteAsync(context, request.PersonId, request.PersonId, null, nameof(RecordPerson),
            (rules, operation, _) =>
            {
                var result = rules.Record(request.DisplayName, request.WorkEmail, request.PersonalContact, operation.Actor, operation.AcceptedAt);
                return ValueTask.FromResult(result.IsSuccess ? Result.Success : Result.Failure(result.Error!));
            }, ct: ct).ConfigureAwait(false);
        return await NativeContent.ResponseAsync<PersonRegistration>(content, request.TenantId, accepted, ct).ConfigureAwait(false);
    }
    public async ValueTask<Result<UnitResult>> ChangeDetailsAsync(IRequestContext<ChangePersonDetails> context, CancellationToken ct)
    {
        var request = context.Request;
        var accepted = await ExecuteAsync(context, request.CommandId, request.PersonId, request.ExpectedRevision,
            nameof(ChangePersonDetails), (rules, operation, _) => ValueTask.FromResult(ToResult(rules.ChangeDetails(
                request.ExpectedRevision, request.DisplayName, request.WorkEmail, request.PersonalContact,
                operation.Actor, operation.AcceptedAt))), ct: ct).ConfigureAwait(false);
        return await NativeContent.ResponseAsync<UnitResult>(content, request.TenantId, accepted, ct).ConfigureAwait(false);
    }
    public async ValueTask<Result<UnitResult>> CorrelateAsync(IRequestContext<CorrelatePersonMembership> context, CancellationToken ct)
    {
        var request = context.Request;
        var accepted = await ExecuteAsync(context, request.CommandId, request.PersonId, request.ExpectedRevision, nameof(CorrelatePersonMembership),
            async (rules, operation, token) =>
            {
                if (request.UserId is { } user)
                {
                    if (user == Uuid.Empty)
                        return Result.Failure(new RequestError(RequestErrorKind.Validation, "A correlated platform member ID cannot be empty."));
                    var member = await reader.HydrateAsync(new Member(request.TenantId, user), token).ConfigureAwait(false);
                    if (!member.IsRegistered || member.UserId != user)
                        return Result.Failure(new RequestError(RequestErrorKind.Validation, "The platform member was not found in the tenant."));
                    if (member.Affiliation == "firm_staff")
                        return Result.Failure(new RequestError(RequestErrorKind.Validation, "Firm staff are not tenant workforce and cannot be correlated to the roster."));
                }
                return ToResult(rules.CorrelateMembership(request.ExpectedRevision, request.UserId, operation.Actor, operation.AcceptedAt));
            }, ct: ct).ConfigureAwait(false);
        return await NativeContent.ResponseAsync<UnitResult>(content, request.TenantId, accepted, ct).ConfigureAwait(false);
    }
    public ValueTask<Result<UnitResult>> LinkMemberAsync(IRequestContext<LinkPersonToMember> context,
        VerifiedSourceProof<MemberPersonLinkAdmitted> admission, CancellationToken ct) =>
        ApplyMemberLinkAsync(context, admission, ct);

    public async ValueTask<Result<UnitResult>> ApplyMemberLinkAsync<T>(IRequestContext<T> context,
        VerifiedSourceProof<MemberPersonLinkAdmitted> admission, CancellationToken ct) where T : IRequestBase, IWorkforceRequest
    {
        var fact = admission.Facts;
        var link = new PersonMemberLink(fact.UserId, fact.MemberId, fact.LinkId, fact.Generation, admission.EventId);
        var stream = new Person(fact.TenantId, fact.PersonId).Stream;
        var operation = fact.Operation with { Owner = stream, FirstOwner = stream, AffectedOwner = stream, ExpectedRevisionOwner = stream };
        var accepted = await ExecuteAsync(context, fact.LinkId, fact.PersonId, null,
            nameof(LinkPersonToMember), (rules, provenance, _) => ValueTask.FromResult(ToResult(rules.LinkMember(link,
                provenance.Actor, provenance.AcceptedAt))), link, admission, operation, ct).ConfigureAwait(false);
        return await NativeContent.ResponseAsync<UnitResult>(content, fact.TenantId, accepted, ct).ConfigureAwait(false);
    }

    public async ValueTask<Result<UnitResult>> UnlinkMemberAsync(IRequestContext<UnlinkPersonFromMember> context,
        PersonMemberLink link, CancellationToken ct)
    {
        var accepted = await ExecuteAsync(context, context.Request.CommandId, context.Request.PersonId, null,
            nameof(UnlinkPersonFromMember), (rules, operation, _) => ValueTask.FromResult(ToResult(rules.UnlinkMember(link,
                operation.Actor, operation.AcceptedAt))), memberLink: link, ct: ct).ConfigureAwait(false);
        return await NativeContent.ResponseAsync<UnitResult>(content, context.Request.TenantId, accepted, ct).ConfigureAwait(false);
    }

    async ValueTask<Result<AcceptedAppendResult>> ExecuteAsync<T>(IRequestContext<T> context, Uuid logical, Uuid personId,
        long? expectedRevision, string command, Func<PersonRules, OperationProvenance, CancellationToken, ValueTask<Result>> mutate,
        PersonMemberLink? memberLink = null, VerifiedSourceProof<MemberPersonLinkAdmitted>? admission = null,
        OperationProvenance? admittedOperation = null, CancellationToken ct = default) where T : IRequestBase, IWorkforceRequest
    {
        var request = context.Request;
        if (request.TenantId == Uuid.Empty || personId == Uuid.Empty || logical == Uuid.Empty || expectedRevision is < 0)
            return Result<AcceptedAppendResult>.Failure(new RequestError(RequestErrorKind.Validation,
                "A person mutation requires tenant, person, logical identity and a nonnegative expected revision."));
        var actor = admittedOperation?.Actor ?? WorkforceActor.From(context);
        var stream = new Person(request.TenantId, personId).Stream;
        var operation = admittedOperation ?? RootOperation.Provenance(logical, command, stream, actor, expectedRevision,
            AuthoredIntentDigest.Compute(request), clock.GetUtcNow()) with
        { FirstOwner = stream };
        var binding = AcceptedOperationBinding.Of(operation);
        PersonPrepared? prepared = null;
        return await operations.ExecuteAsync(new NativeOperation<Person>(binding,
            () => new Person(request.TenantId, personId, logical), value => value.Acceptance,
            async (owner, token) =>
            {
                if (command == nameof(RecordPerson) && owner.IsCreated)
                    return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Conflict,
                        "The person already exists; a legacy write is not an identified creation receipt."));
                var snapshot = await people.ReadAsync(owner, token).ConfigureAwait(false);
                var rules = snapshot.Rules;
                var changed = await mutate(rules, operation, token).ConfigureAwait(false);
                if (!changed.IsSuccess)
                    return Result<FirstResponseDescriptor>.Failure(changed.Error!);
                prepared = await PersonContent.FreezeAsync(content, snapshot, rules, operation, memberLink, token).ConfigureAwait(false);
                return Result<FirstResponseDescriptor>.Success(prepared.Response);
            }, (Person owner, ImmutableContentRef frozen) => owner.Append(prepared!, operation, frozen, admission)), context, ct).ConfigureAwait(false);
    }
    static Result ToResult(CommandFailure? failure) => failure is null ? Result.Success : Result.Failure(failure.ToRequestError());
}
