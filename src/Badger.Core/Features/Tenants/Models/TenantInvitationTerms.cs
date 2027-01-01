using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.UserIdentities.Aggregates;
namespace Badger.Features.Tenants.Models;

/// <summary>
///     The exact recipient, purpose and scopes an invitation offers. Guest program scopes are normalized to ordinal
///     identifier order so equal scopes always freeze the same manifest.
/// </summary>
public sealed record TenantInvitationTerms(string EmailAddress, string Affiliation, bool Administrator,
    string? BuiltInRole, IReadOnlyList<Uuid>? GuestProgramIds, DateOnly? GuestExpiresOn, Uuid InvitedBy,
    string? InvitedByDisplay)
{
    /// <summary>Builds the terms of a non-guest invitation.</summary>
    public static TenantInvitationTerms ForMember(string emailAddress, string affiliation, bool administrator,
        string? builtInRole, Uuid invitedBy) =>
        new(emailAddress, affiliation, administrator, builtInRole, null, null, invitedBy, null);

    /// <summary>Builds the terms of a guest invitation with normalized, de-duplicated-or-rejected program scopes.</summary>
    public static TenantInvitationTerms ForGuest(string emailAddress, IReadOnlyList<Uuid>? programIds,
        DateOnly expiresOn, Uuid invitedBy, string? invitedByDisplay) =>
        new(emailAddress, "guest", false, null,
            programIds?.OrderBy(id => id.ToString(), StringComparer.Ordinal).ToArray(), expiresOn, invitedBy,
            invitedByDisplay);
}
