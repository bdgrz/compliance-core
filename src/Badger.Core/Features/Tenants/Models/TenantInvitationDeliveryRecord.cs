using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
namespace Badger.Features.Tenants.Models;

/// <summary>
///     The technical state of the delivery process of one invitation, keyed by tenant and invitation id: every
///     provider attempt, its result and the terminal outcome. It never enters a domain event stream, and the
///     bearer token never enters it.
/// </summary>
public sealed record TenantInvitationDeliveryRecord(Uuid TenantId, Uuid InvitationId, string Status,
    IReadOnlyList<TenantInvitationDeliveryAttempt> Attempts, long Version)
{
    /// <summary>No terminal outcome has been recorded.</summary>
    public const string Pending = "pending";

    /// <summary>The provider accepted the attempt.</summary>
    public const string Delivered = "delivered";

    /// <summary>The attempt definitely failed and the invitation needs an explicit new invitation.</summary>
    public const string Failed = "failed";

    /// <summary>The provider outcome is uncertain and the invitation must not be resent automatically.</summary>
    public const string Unknown = "unknown";

    /// <summary>A new record without attempts.</summary>
    public static TenantInvitationDeliveryRecord Start(Uuid tenantId, Uuid invitationId) =>
        new(tenantId, invitationId, Pending, [], 0);

    /// <summary>True once the outcome of the delivery is recorded.</summary>
    public bool IsTerminal => Status is Delivered or Failed or Unknown;

    /// <summary>The identity of the single attempt of an invitation; a resumed send reuses it.</summary>
    public static Uuid AttemptIdFor(Uuid invitationId) =>
        Uuid.CreateVersion5(invitationId, "tenant-invitation-delivery-attempt:1");

    /// <summary>The recorded attempt, if the send began.</summary>
    public TenantInvitationDeliveryAttempt? Attempt(Uuid attemptId) =>
        Attempts.FirstOrDefault(attempt => attempt.AttemptId == attemptId);

    /// <summary>A copy with the attempt begun, or this record when it already exists.</summary>
    public TenantInvitationDeliveryRecord Begin(Uuid attemptId, DateTimeOffset startedAt) =>
        Attempt(attemptId) is not null
            ? this
            : this with
            {
                Attempts = [.. Attempts, new TenantInvitationDeliveryAttempt(attemptId, startedAt,
                    TenantInvitationDeliveryAttempt.InFlight, null, null)],
            };

    /// <summary>A copy with the provider result stored on the attempt.</summary>
    public TenantInvitationDeliveryRecord WithResult(Uuid attemptId, string result, string? failureCode,
        DateTimeOffset at) =>
        this with
        {
            Attempts = [.. Attempts.Select(attempt => attempt.AttemptId == attemptId
                ? attempt with { Result = result, FailureCode = failureCode, ResultAt = at }
                : attempt)],
        };
}
