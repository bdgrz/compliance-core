using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Events;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Providers.Projections;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.AccessControl.Aggregates;

public sealed class AccessGrant : Aggregate
{
    readonly Uuid _tenantId;
    AccessGrantTerms? _terms;
    Uuid? _membershipEpisodeId;
    bool _isRevoked;
    ActorReference? _revokedBy;
    Uuid _issuedEventId;

    public bool IsRevoked => _isRevoked;
    public Uuid? MembershipEpisodeId => _membershipEpisodeId;

    public AccessGrant(Uuid tenantId, Uuid grantId)
        : base(grantId, new EventStreamAddress(tenantId.ToString(), "access-grants", grantId.ToString()))
    {
        _tenantId = tenantId;
        On<AccessGrantIssued>(ev =>
        {
            _terms = ev.Terms;
            _membershipEpisodeId = ev.MembershipEpisodeId;
            _issuedEventId = ev.Metadata.EventId;
        });
        On<AccessGrantRevoked>(ev =>
        {
            _isRevoked = true;
            _revokedBy = ev.RevokedBy;
        });
    }

    public Result Issue(AccessGrantTerms terms, Uuid? membershipEpisodeId = null)
    {
        var validation = Validate(terms, membershipEpisodeId);
        if (validation is not null)
            return Result.Failure(validation);

        if (ReplayIssue(new AccessGrantProposal(terms.Principal, terms.RoleId, terms.Scope,
                terms.Source, terms.EffectiveFrom, terms.EffectiveUntil), terms.GrantedBy) is { } retry)
            return retry.IsSuccess && membershipEpisodeId != _membershipEpisodeId
                ? Result.Failure(new RequestError(RequestErrorKind.Conflict,
                    "The grant identity already accepted another membership episode."))
                : retry;

        RaiseEvent(new AccessGrantIssued(_tenantId, Id, terms, membershipEpisodeId));
        return Result.Success;
    }

    /// <summary>
    /// Resolves the immutable creation receipt without consulting current grant, member, role or source state.
    /// A successful replay never reissues a revoked grant or rebinds its original membership episode.
    /// </summary>
    public Result? ReplayIssue(AccessGrantProposal? proposal, ActorReference actor)
    {
        if (_terms is not { } original)
            return null;
        var authored = new AccessGrantProposal(original.Principal, original.RoleId, original.Scope,
            original.Source, original.EffectiveFrom, original.EffectiveUntil);
        return proposal == authored && actor.Kind == original.GrantedBy.Kind && actor.Id == original.GrantedBy.Id
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The grant identity already accepted another proposal or original actor."));
    }

    public Result Revoke(ActorReference revokedBy, DateTimeOffset revokedAt)
    {
        if (_terms is null)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound, "The access grant was not found."));
        if (!IsValidActor(revokedBy) || revokedAt == default)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A grant revocation requires an actor and timestamp."));
        if (_isRevoked)
            return _revokedBy is { } original && original.Kind == revokedBy.Kind && original.Id == revokedBy.Id
                ? Result.Success
                : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                    "The access grant was already revoked by another actor."));

        RaiseEvent(new AccessGrantRevoked(_tenantId, Id, revokedBy, revokedAt));
        return Result.Success;
    }

    internal Result RevokeForRetirement(MembershipTerminationProof proof, Uuid issuedEventId,
        DateTimeOffset revokedAt)
    {
        if (proof.TenantId != _tenantId || proof.MembershipEpisodeId == Uuid.Empty || proof.EventId == Uuid.Empty ||
            issuedEventId == Uuid.Empty)
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "Exact retirement and grant proofs are required."));
        if (_terms is null)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The proven grant is not available yet.", isTransient: true));
        if (_isRevoked || _issuedEventId != issuedEventId || _membershipEpisodeId != proof.MembershipEpisodeId ||
            _terms.Principal.Kind != AccessGrantPrincipalKind.Member || _terms.Principal.Id != proof.MemberId)
            return Result.Success;
        return Revoke(ActorReference.ForMember(proof.ActorMemberId, proof.ActorDisplay), revokedAt);
    }

    RequestError? Validate(AccessGrantTerms terms, Uuid? membershipEpisodeId)
    {
        if (terms is null || terms.Principal is null || terms.Scope is null || terms.Source is null)
            return new RequestError(RequestErrorKind.Validation, "An access grant requires complete terms.");
        if (membershipEpisodeId == Uuid.Empty)
            return new RequestError(RequestErrorKind.Validation, "A membership episode id must not be empty.");
        if (terms.Principal.Id == Uuid.Empty || !Enum.IsDefined(terms.Principal.Kind) ||
            terms.RoleId == Uuid.Empty || terms.Scope.Id == Uuid.Empty ||
            !Enum.IsDefined(terms.Scope.Kind) || !IsValidActor(terms.GrantedBy) ||
            string.IsNullOrWhiteSpace(terms.Source.Kind) || string.IsNullOrWhiteSpace(terms.Source.Id) ||
            terms.EffectiveFrom == default ||
            terms.EffectiveUntil is { } until && until <= terms.EffectiveFrom)
            return new RequestError(RequestErrorKind.Validation, "The access grant terms are invalid.");
        if (terms.Scope.Kind == AccessGrantScopeKind.Organization && terms.Scope.Id != _tenantId)
            return new RequestError(RequestErrorKind.Validation, "An organization scope requires an organization id.");
        if (terms.Scope.Kind == AccessGrantScopeKind.SharedResource &&
            string.IsNullOrWhiteSpace(terms.Scope.ResourceType))
            return new RequestError(RequestErrorKind.Validation,
                "A shared resource scope requires its resource type.");
        if (terms.Scope.Kind != AccessGrantScopeKind.SharedResource && terms.Scope.ResourceType is not null)
            return new RequestError(RequestErrorKind.Validation,
                "Only a shared resource scope may specify a resource type.");
        return null;
    }

    static bool IsValidActor(ActorReference? actor) =>
        actor is { Kind: "member" } &&
        !string.IsNullOrWhiteSpace(actor.Id) && !string.IsNullOrWhiteSpace(actor.Display);
}
