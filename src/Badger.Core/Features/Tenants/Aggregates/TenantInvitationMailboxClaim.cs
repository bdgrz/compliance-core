using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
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
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Events;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.Work.Authorizers;
namespace Badger.Features.Tenants.Aggregates;

/// <summary>
///     The single pending invitation of one tenant mailbox, keyed by tenant and normalized email. The holding
///     invitation id and the generation are state: every release compares both, and the generation is never part of
///     the stream key, so an accepted or expired invitation never blocks a later one.
/// </summary>
public sealed class TenantInvitationMailboxClaim : Aggregate
{
    /// <summary>The release reason recorded when the invitation was accepted.</summary>
    public const string AcceptedReason = "accepted";

    /// <summary>The release reason recorded when Member refuses the reserved acceptance.</summary>
    public const string RefusedReason = "acceptance_refused";

    /// <summary>The release reason recorded when a later invitation superseded an unusable holder.</summary>
    public const string SupersededReason = "superseded";

    readonly Uuid _tenantId;
    readonly string _emailAddress;
    Uuid _holder;
    long _holderGeneration;
    long _generation;
    DateTimeOffset _claimedAt;

    public TenantInvitationMailboxClaim(Uuid tenantId, string emailAddress)
        : this(tenantId, Normalize(emailAddress), IdFor(tenantId, Normalize(emailAddress)))
    {
    }

    TenantInvitationMailboxClaim(Uuid tenantId, string normalized, Uuid id)
        : base(id, new EventStreamAddress(tenantId.ToString(), "tenant-invitation-mailboxes", id.ToString()))
    {
        _tenantId = tenantId;
        _emailAddress = normalized;
        On<TenantInvitationMailboxClaimed>(claimed =>
        {

            _holder = claimed.InvitationId;
            _holderGeneration = claimed.Generation;
            _generation = claimed.Generation;
            _claimedAt = claimed.ClaimedAt;
        });
        On<TenantInvitationMailboxReleased>(released =>
        {

            _holder = Uuid.Empty;
            _holderGeneration = 0;
        });
    }

    /// <summary>The invitation currently holding the mailbox, or <see cref="Uuid.Empty" />.</summary>
    public Uuid Holder => _holder;

    /// <summary>The generation of the current holder.</summary>
    public long HolderGeneration => _holderGeneration;

    /// <summary>When the current holder claimed the mailbox.</summary>
    public DateTimeOffset ClaimedAt => _claimedAt;

    /// <summary>The identity of the claim of one tenant mailbox.</summary>
    public static Uuid IdFor(Uuid tenantId, string normalizedEmail) =>
        AggregateIdentity.Create("TenantInvitationMailboxClaim", tenantId, normalizedEmail);

    /// <summary>
    ///     Claims the mailbox for <paramref name="invitationId" /> and returns the claim generation. The holder
    ///     claiming again keeps its generation. Another holder is replaced only when the caller names exactly that
    ///     holder and generation as unusable, so a concurrent claim in between conflicts instead of overwriting.
    /// </summary>
    public Result<long> Claim(Uuid invitationId, DateTimeOffset now, Uuid supersededHolder = default,
        long supersededGeneration = 0)
    {
        if (invitationId == Uuid.Empty || now == default)
            return Result<long>.Failure(new RequestError(RequestErrorKind.Validation,
                "A mailbox claim requires an invitation and a time."));
        if (_holder == invitationId)
            return Result<long>.Success(_holderGeneration);
        if (_holder != Uuid.Empty)
        {
            if (supersededHolder != _holder || supersededGeneration != _holderGeneration)
                return Result<long>.Failure(PendingInvitationConflict);
            RaiseEvent(new TenantInvitationMailboxReleased(_tenantId, _emailAddress, _holder, _holderGeneration,
                SupersededReason, now));
        }

        var generation = _generation + 1;
        RaiseEvent(new TenantInvitationMailboxClaimed(_tenantId, _emailAddress, invitationId, generation, now));
        return Result<long>.Success(generation);
    }

    /// <summary>
    ///     Releases the mailbox when the named invitation and generation still hold it. Any other release is a
    ///     no-op, so a late callback of an old generation can never affect a newer invitation.
    /// </summary>
    public Result Release(Uuid invitationId, long generation, string reason, DateTimeOffset now)
    {
        if (invitationId == Uuid.Empty || generation < 1 || string.IsNullOrWhiteSpace(reason) || now == default)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A mailbox release requires the invitation, generation, reason and time."));
        if (_holder != invitationId || _holderGeneration != generation)
            return Result.Success;
        RaiseEvent(new TenantInvitationMailboxReleased(_tenantId, _emailAddress, invitationId, generation, reason, now));
        return Result.Success;
    }

    /// <summary>The conflict for a mailbox that already has a usable pending invitation.</summary>
    public static RequestError PendingInvitationConflict { get; } = new(RequestErrorKind.Conflict,
        "A pending invitation already exists for this email address.", false);

    static string Normalize(string emailAddress) =>
        EmailAddresses.TryNormalize(emailAddress, out var normalized)
            ? normalized
            : throw new ArgumentException("A valid email address is required.", nameof(emailAddress));
}
