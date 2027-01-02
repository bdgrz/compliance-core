using System.Security.Cryptography;
using System.Text;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Events;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.Work.Authorizers;
namespace Badger.Features.Tenants.Aggregates;

/// <summary>
///     One immutable invitation offer, identified by its client-chosen invitation id: the exact recipient, purpose,
///     scopes and expiry, one verified token and at most one accepting user. Creation and acceptance are native
///     operations of this owner; delivery attempts and the mailbox claim live in their own owners.
/// </summary>
public sealed class TenantInvitation : Aggregate
{
    /// <summary>Lifetime of an invitation token.</summary>
    public static TimeSpan Lifetime { get; } = TimeSpan.FromDays(7);

    /// <summary>Reason recorded when Member refuses a reserved acceptance due to a live episode.</summary>
    public const string MemberLiveEpisodeReason = "member_live_episode";

    /// <summary>Stream position of the accepted fact after invitation creation and acceptance reservation.</summary>
    public const ulong AcceptanceWithReservationVersion = 3;

    readonly Uuid _tenantId;
    readonly Uuid _invitationId;
    string? _emailAddress;
    string? _tokenHash;
    DateTimeOffset _expiresAt;
    string? _affiliation;
    Uuid _invitedBy;
    string? _invitedByDisplay;
    DateTimeOffset _invitedAt;
    bool _administrator;
    string? _builtInRole;
    ImmutableContentRef? _guestProgramIdsManifest;
    DateOnly? _guestExpiresOn;
    long _mailboxGeneration;
    bool _created;
    bool _accepted;
    Uuid _acceptedUserId;
    TenantInvitationAcceptanceStarted? _acceptanceStarted;
    TenantInvitationAcceptanceRefused? _acceptanceRefused;

    /// <summary>Opens the invitation owner; <paramref name="selectedLogicalId" /> selects the operation to resolve for a retry.</summary>
    public TenantInvitation(Uuid tenantId, Uuid invitationId, Uuid selectedLogicalId = default)
        : base(invitationId, new EventStreamAddress(tenantId.ToString(), "tenant-invitations", invitationId.ToString()))
    {
        _tenantId = tenantId;
        _invitationId = invitationId;
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<TenantMemberInvited>(invited => ApplyInvitation(invited));
        On<TenantInvitationAcceptanceStarted>(started => ApplyAcceptanceStarted(started));
        On<TenantInvitationAcceptanceRefused>(refused => ApplyAcceptanceRefused(refused));
        On<TenantInvitationAccepted>(accepted => ApplyAcceptance(accepted));
    }

    /// <summary>Acceptance of the logical operation this hydration was selected for.</summary>
    public NativeAcceptance Acceptance { get; }

    public bool IsCreated => _created;
    public bool IsAccepted => _accepted;
    public bool IsAcceptanceRefused => _acceptanceRefused is not null;
    public TenantInvitationAcceptanceStarted? AcceptanceStarted => _acceptanceStarted;
    public Uuid AcceptedUserId => _acceptedUserId;
    public string? EmailAddress => _emailAddress;
    public string? Affiliation => _affiliation;
    public bool Administrator => _administrator;
    public string? BuiltInRole => _builtInRole;
    public DateTimeOffset ExpiresAt => _expiresAt;
    public DateOnly? GuestExpiresOn => _guestExpiresOn;
    public ImmutableContentRef? GuestProgramIdsManifest => _guestProgramIdsManifest;
    public long MailboxGeneration => _mailboxGeneration;

    /// <summary>True once the invitation can no longer be accepted by time: its token or guest membership ended.</summary>
    public bool IsExpiredAt(DateTimeOffset now) => _created && (now >= _expiresAt ||
        _guestExpiresOn is { } endDate && DateOnly.FromDateTime(now.UtcDateTime) > endDate);

    /// <summary>
    ///     Checks the terms of a new invitation against the offer rules without raising anything; the first half of
    ///     the native acceptance pair.
    /// </summary>
    public Result PrepareInvite(TenantInvitationTerms terms, string tokenHash, DateTimeOffset expiresAt,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(terms);
        if (!EmailAddresses.TryNormalize(terms.EmailAddress, out var normalized) || normalized != terms.EmailAddress)
            return Failure(RequestErrorKind.Validation, "Enter a valid email address.");
        var isGuest = terms.Affiliation == "guest";
        if (terms.Affiliation is not ("client_personnel" or "firm_staff" or "guest"))
            return Failure(RequestErrorKind.Validation,
                "Affiliation must be client_personnel, firm_staff, or guest.");
        if (isGuest && (terms.Administrator || terms.BuiltInRole is not null ||
                        terms.GuestProgramIds is not { Count: > 0 } programs ||
                        programs.Any(id => id == Uuid.Empty) ||
                        programs.Distinct().Count() != programs.Count ||
                        terms.GuestExpiresOn is not { } endDate ||
                        endDate <= DateOnly.FromDateTime(now.UtcDateTime) || endDate == DateOnly.MaxValue ||
                        string.IsNullOrWhiteSpace(terms.InvitedByDisplay)))
            return Failure(RequestErrorKind.Validation,
                "A guest invitation requires scoped programs, a future membership end date, and no administrator or built-in role.");
        if (!isGuest && (terms.GuestProgramIds is not null || terms.GuestExpiresOn is not null))
            return Failure(RequestErrorKind.Validation,
                "Only a guest invitation may include guest program scopes or an end date.");
        if (terms.Administrator && terms.Affiliation != "client_personnel")
            return Failure(RequestErrorKind.Validation, "The first administrator must be client personnel.");
        if (terms.Administrator && terms.BuiltInRole is not null)
            return Failure(RequestErrorKind.Validation,
                "A first-administrator invitation cannot select a second role.");
        if (terms.BuiltInRole is not null &&
            (terms.Affiliation != "client_personnel" || BuiltInRbac.TeamIdForRole(_tenantId, terms.BuiltInRole) is null))
            return Failure(RequestErrorKind.Validation,
                "A built-in role requires client personnel and a supported role value.");
        if (_created)
            return Failure(RequestErrorKind.Conflict, "The invitation already exists with different terms.");
        if (!IsTokenHash(tokenHash) || expiresAt != now + Lifetime || terms.InvitedBy == Uuid.Empty || now == default)
            return Failure(RequestErrorKind.Validation, "A valid invitation is required.");
        return Result.Success;
    }

    /// <summary>
    ///     Accepts the creation as the native fact of <paramref name="operation" />. The logical id of the operation
    ///     is the invitation id; <paramref name="mailboxGeneration" /> is the generation of the claim it was
    ///     published under.
    /// </summary>
    public Result Invite(OperationProvenance operation, ImmutableContentRef firstResponse, TenantInvitationTerms terms,
        string tokenHash, string? tokenKeyId, DateTimeOffset expiresAt, DateTimeOffset now, long mailboxGeneration,
        ImmutableContentRef? guestProgramIdsManifest)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(firstResponse);
        if (operation.LogicalId != _invitationId || operation.Owner != Stream)
            return Failure(RequestErrorKind.Validation, "An invitation requires its own logical operation.");
        var prepared = PrepareInvite(terms, tokenHash, expiresAt, now);
        if (!prepared.IsSuccess)
            return prepared;
        if (mailboxGeneration < 1 || (terms.Affiliation == "guest") != (guestProgramIdsManifest is not null))
            return Failure(RequestErrorKind.Validation, "An invitation requires its mailbox claim and exact scopes.");
        RaiseEvent(new TenantMemberInvited(_tenantId, _invitationId, terms.EmailAddress, terms.Affiliation,
            terms.Administrator, tokenHash, expiresAt, terms.InvitedBy, terms.BuiltInRole, tokenKeyId,
            guestProgramIdsManifest, terms.GuestExpiresOn, now, terms.InvitedByDisplay?.Trim(), mailboxGeneration,
            operation, firstResponse));
        return Result.Success;
    }

    /// <summary>
    ///     Checks an acceptance against the pending offer without raising anything. An exact retry of an accepted
    ///     operation never reaches this check, so expiry cannot turn a replay into a failure.
    /// </summary>
    public Result PrepareAccept(Uuid userId, string emailAddress, string token, DateTimeOffset now)
    {
        if (!_created || _tokenHash is null)
            return Failure(RequestErrorKind.Validation, "A valid invitation token is required.");
        if (_accepted)
            return Failure(RequestErrorKind.Forbidden, "The invitation belongs to another user.");
        if (_acceptanceRefused is not null)
            return Failure(RequestErrorKind.Conflict, "The invitation acceptance was refused.");
        if (userId == Uuid.Empty || string.IsNullOrWhiteSpace(token))
            return Failure(RequestErrorKind.Validation, "A valid invitation token is required.");
        if (_acceptanceStarted is { } started && started.UserId != userId)
            return Failure(RequestErrorKind.Conflict, "The invitation acceptance is reserved for another user.");
        if (!EmailAddresses.TryNormalize(emailAddress, out var normalized) || normalized != _emailAddress)
            return Failure(_acceptanceStarted is null ? RequestErrorKind.Validation : RequestErrorKind.Conflict,
                "The invitation token is invalid.");
        if (_acceptanceStarted is null && now >= _expiresAt)
            return Failure(RequestErrorKind.Validation, "The invitation has expired.");
        if (_acceptanceStarted is null && _invitedAt != default && now < _invitedAt)
            return Failure(RequestErrorKind.Validation, "An invitation cannot be accepted before it was issued.");
        if (_acceptanceStarted is null && _affiliation == "guest" && _guestExpiresOn is { } guestExpiresOn &&
            DateOnly.FromDateTime(now.UtcDateTime) > guestExpiresOn)
            return Failure(RequestErrorKind.Validation, "The guest membership has expired.");

        var suppliedHash = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        var expectedHash = Convert.FromHexString(_tokenHash);
        return CryptographicOperations.FixedTimeEquals(suppliedHash, expectedHash)
            ? Result.Success
            : Failure(RequestErrorKind.Validation, "The invitation token is invalid.");
    }

    /// <summary>
    ///     Reserves the invitation for one user before Member decides episode admission. An exact retry observes the
    ///     same reservation and appends nothing; another user cannot take over the invitation.
    /// </summary>
    public Result StartAcceptance(Uuid userId, string emailAddress, string token, DateTimeOffset now,
        ImmutableContentRef? acceptedGuestProgramIdsManifest)
    {
        var prepared = PrepareAccept(userId, emailAddress, token, now);
        if (!prepared.IsSuccess)
            return prepared;
        if (!SameScope(_guestProgramIdsManifest, acceptedGuestProgramIdsManifest))
            return Failure(RequestErrorKind.Conflict, "The accepted guest scope differs from the offer.");
        if (_acceptanceStarted is { } current)
            return current.UserId == userId && SameScope(current.AcceptedGuestProgramIdsManifest,
                    acceptedGuestProgramIdsManifest)
                ? Result.Success
                : Failure(RequestErrorKind.Conflict, "The invitation acceptance is reserved with different terms.");

        RaiseEvent(new TenantInvitationAcceptanceStarted(_tenantId, _invitationId, userId, now,
            acceptedGuestProgramIdsManifest));
        return Result.Success;
    }

    /// <summary>Records the authoritative Member refusal for a reserved acceptance.</summary>
    public Result RefuseAcceptance(Uuid userId, string reason, DateTimeOffset now)
    {
        if (now == default || userId == Uuid.Empty || reason != MemberLiveEpisodeReason)
            return Failure(RequestErrorKind.Validation, "A valid Member refusal is required.");
        if (_accepted || _acceptanceStarted is null || _acceptanceStarted.UserId != userId)
            return Failure(RequestErrorKind.Conflict, "A matching pending invitation acceptance is required.");
        if (_acceptanceRefused is { } refused)
            return refused.UserId == userId && refused.Reason == reason
                ? Result.Success
                : Failure(RequestErrorKind.Conflict, "The invitation acceptance has a different refusal.");

        RaiseEvent(new TenantInvitationAcceptanceRefused(_tenantId, _invitationId, userId, _emailAddress!, reason));
        return Result.Success;
    }

    /// <summary>
    ///     Accepts the acceptance as the native fact of <paramref name="operation" />. The accepted guest scope
    ///     manifest must carry exactly the offered scope content.
    /// </summary>
    public Result Accept(OperationProvenance operation, ImmutableContentRef firstResponse, Uuid userId,
        string emailAddress, string token, DateTimeOffset now, ImmutableContentRef? acceptedGuestProgramIdsManifest)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(firstResponse);
        if (operation.LogicalId != TenantInvitationIds.AcceptanceOf(_invitationId) || operation.Owner != Stream)
            return Failure(RequestErrorKind.Validation, "An acceptance requires its own logical operation.");
        var prepared = PrepareAccept(userId, emailAddress, token, now);
        if (!prepared.IsSuccess)
            return prepared;
        if (!SameScope(_guestProgramIdsManifest, acceptedGuestProgramIdsManifest))
            return Failure(RequestErrorKind.Conflict, "The accepted guest scope differs from the offer.");
        RaiseEvent(new TenantInvitationAccepted(_tenantId, _invitationId, userId, _emailAddress!, _affiliation!,
            _administrator, _builtInRole, acceptedGuestProgramIdsManifest, _guestExpiresOn, now, _invitedBy,
            _invitedByDisplay, operation, firstResponse));
        return Result.Success;
    }

    void ApplyInvitation(TenantMemberInvited invited)
    {
        Acceptance.Observe(invited);


        var isGuest = invited.Affiliation == "guest";


        _created = true;
        _emailAddress = invited.EmailAddress;
        _tokenHash = invited.TokenHash;
        _expiresAt = invited.ExpiresAt;
        _affiliation = invited.Affiliation;
        _invitedBy = invited.InvitedBy;
        _invitedByDisplay = invited.InvitedByDisplay?.Trim();
        _invitedAt = invited.InvitedAt;
        _administrator = invited.Administrator;
        _builtInRole = invited.BuiltInRole;
        _guestProgramIdsManifest = invited.GuestProgramIdsManifest;
        _guestExpiresOn = invited.GuestExpiresOn;
        _mailboxGeneration = invited.MailboxGeneration;
    }

    void ApplyAcceptance(TenantInvitationAccepted accepted)
    {
        if (!_created || _accepted || _acceptanceRefused is not null || accepted.TenantId != _tenantId || accepted.InvitationId != _invitationId ||
            accepted.UserId == Uuid.Empty || accepted.Operation is null || accepted.Operation.Owner != Stream ||
            accepted.Operation.LogicalId != TenantInvitationIds.AcceptanceOf(_invitationId))
            throw new InvalidOperationException("An invitation acceptance must identify its pending owner and its own operation.");
        if (_acceptanceStarted is { } started &&
            (started.UserId != accepted.UserId || started.StartedAt != accepted.AcceptedAt ||
             !SameScope(started.AcceptedGuestProgramIdsManifest, accepted.GuestProgramIdsManifest)))
            throw new InvalidOperationException("An invitation acceptance must complete its exact reserved user, time and scope.");
        if (accepted.AcceptedAt >= _expiresAt ||
            _guestExpiresOn is { } guestEnd && DateOnly.FromDateTime(accepted.AcceptedAt.UtcDateTime) > guestEnd)
            throw new InvalidOperationException("An invitation acceptance cannot be recorded after the invitation or guest membership expired.");
        if (accepted.AcceptedAt < _invitedAt || accepted.EmailAddress != _emailAddress ||
            accepted.Affiliation != _affiliation || accepted.Administrator != _administrator ||
            accepted.BuiltInRole != _builtInRole || !SameScope(_guestProgramIdsManifest, accepted.GuestProgramIdsManifest) ||
            accepted.GuestExpiresOn != _guestExpiresOn || accepted.InvitedBy != _invitedBy ||
            accepted.InvitedByDisplay != _invitedByDisplay)
            throw new InvalidOperationException("An invitation acceptance must preserve the exact issued invitation terms.");

        Acceptance.Observe(accepted);
        _accepted = true;
        _acceptedUserId = accepted.UserId;
    }

    void ApplyAcceptanceStarted(TenantInvitationAcceptanceStarted started)
    {
        if (!_created || _accepted || _acceptanceStarted is not null || _acceptanceRefused is not null ||
            started.TenantId != _tenantId || started.InvitationId != _invitationId || started.UserId == Uuid.Empty ||
            started.StartedAt < _invitedAt || started.StartedAt >= _expiresAt ||
            _guestExpiresOn is { } guestEnd && DateOnly.FromDateTime(started.StartedAt.UtcDateTime) > guestEnd ||
            !SameScope(_guestProgramIdsManifest, started.AcceptedGuestProgramIdsManifest))
            throw new InvalidOperationException("An invitation acceptance reservation must preserve its live offer and exact scope.");
        _acceptanceStarted = started;
    }

    void ApplyAcceptanceRefused(TenantInvitationAcceptanceRefused refused)
    {
        if (!_created || _accepted || _acceptanceStarted is null || _acceptanceRefused is not null ||
            refused.TenantId != _tenantId || refused.InvitationId != _invitationId ||
            refused.UserId != _acceptanceStarted.UserId || refused.EmailAddress != _emailAddress ||
            refused.Reason != MemberLiveEpisodeReason)
            throw new InvalidOperationException("An invitation acceptance refusal must resolve its reserved user.");
        _acceptanceRefused = refused;
    }

    // The accepted manifest is separate content under its own schema; equal scope means equal bytes and digest.
    static bool SameScope(ImmutableContentRef? offered, ImmutableContentRef? accepted) =>
        offered is null ? accepted is null
            : accepted is not null && offered.Sha256 == accepted.Sha256 && offered.Bytes == accepted.Bytes;

    static bool IsTokenHash(string? tokenHash) => tokenHash is { Length: 64 } && tokenHash.All(Uri.IsHexDigit);

    static Result Failure(RequestErrorKind kind, string message) => Result.Failure(new RequestError(kind, message));
}
