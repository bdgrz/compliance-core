using System.Security.Cryptography;
using System.Text;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Services;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Commands;
using Badger.Features.Work.Authorizers;
using Badger.Features.Workforce.Models;
namespace Badger.Tests;

/// <summary>Builds well-formed native invitation facts and terms for tests that exercise the invitation owner directly.</summary>
static class TenantInvitationFacts
{
    public static readonly DateTimeOffset At = new(2026, 10, 18, 12, 0, 0, TimeSpan.Zero);

    static readonly ActorReference Actor = ActorReference.ForSystemProcess("system", "system");

    public static string HashOf(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    /// <summary>A frozen response reference of the right schema; nothing reads it back.</summary>
    public static ImmutableContentRef Response() => new(Uuid.CreateVersion4(), new string('b', 64), 2,
        "application/json", "first-response-descriptor.v1");

    /// <summary>A guest scope manifest reference whose digest stands for the scope content.</summary>
    public static ImmutableContentRef Scope(string schema, string digest = "") => new(Uuid.CreateVersion4(),
        digest.Length == 0 ? new string('5', 64) : digest, 40, "application/json", schema);

    public static OperationProvenance Provenance(TenantInvitation invitation, Uuid logicalId, string kind = "InviteOrganizationMember",
        ActorReference? actor = null) =>
        new(logicalId, logicalId, null, kind, actor ?? Actor, invitation.Stream, "initial", null, new string('a', 64), At,
            invitation.Stream, invitation.Stream);

    public static TenantInvitationTerms Member(string email = "member@example.com", string affiliation = "client_personnel",
        bool administrator = false, string? role = null, Uuid invitedBy = default) =>
        TenantInvitationTerms.ForMember(email, affiliation, administrator, role,
            invitedBy == Uuid.Empty ? Uuid.CreateVersion4() : invitedBy);

    public static TenantInvitationTerms Guest(IReadOnlyList<Uuid> programs, DateOnly expiresOn,
        string email = "guest@example.com", string? display = "Org Admin") =>
        TenantInvitationTerms.ForGuest(email, programs, expiresOn, Uuid.CreateVersion4(), display);

    /// <summary>Accepts the creation of the invitation under its own id; the token is hashed from <paramref name="token" />.</summary>
    public static Result Invite(this TenantInvitation invitation, Uuid invitationId, TenantInvitationTerms terms, string token,
        DateTimeOffset? now = null, DateTimeOffset? expiresAt = null, long generation = 1,
        ImmutableContentRef? scope = null, string? keyId = "current")
    {
        var at = now ?? At;
        return invitation.Invite(Provenance(invitation, invitationId), Response(), terms, HashOf(token), keyId,
            expiresAt ?? at.AddDays(7), at, generation,
            scope ?? (terms.Affiliation == "guest" ? Scope(TenantInvitationAdmissionSchema) : null));
    }

    /// <summary>Accepts the acceptance of the invitation under its derived acceptance id.</summary>
    public static Result Accept(this TenantInvitation invitation, Uuid invitationId, Uuid userId, string email, string token,
        DateTimeOffset? now = null, ImmutableContentRef? scope = null, ImmutableContentRef? offered = null) =>
        invitation.Accept(Provenance(invitation, TenantInvitationIds.AcceptanceOf(invitationId), "AcceptTenantInvitation"),
            Response(), userId, email, token, now ?? At, scope ?? offered ?? invitation.GuestProgramIdsManifest);

    const string TenantInvitationAdmissionSchema = TenantInvitationAdmission.GuestScopeSchema;
}
