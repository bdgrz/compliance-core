using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessReviews.Models;
using Badger.Features.AccessReviews.Projections;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.Snapshots.Aggregates;
using Badger.Features.Snapshots.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.AccessReviews.Services;

/// <summary>
///     The canonical v1 rows of an accepted access population: one header row and one row per
///     observed principal, entitlement, membership, and direct assignment, keyed by provider IDs.
/// </summary>
public static class AccessPopulationContent
{
    public const string Kind = "access_population";
    const string HeaderKey = "header";
    const string PrincipalPrefix = "principal/";
    const string EntitlementPrefix = "entitlement/";
    const string MemberPrefix = "group_member/";
    const string AssignmentPrefix = "access_assignment/";

    public static IReadOnlyList<PopulationRow> Rows(AccessPopulationHeader header,
        AccessPopulationFacts facts)
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(facts);
        var json = ComplianceCoreJsonContext.Default;
        var rows = new List<PopulationRow>
        {
            new(HeaderKey, JsonSerializer.SerializeToElement(header, json.AccessPopulationHeader)),
        };
        rows.AddRange(facts.Principals.Select(principal => new PopulationRow(
            PrincipalPrefix + principal.ProviderSubjectId,
            JsonSerializer.SerializeToElement(principal, json.AccessPrincipalFact))));
        rows.AddRange(facts.Entitlements.Select(entitlement => new PopulationRow(
            EntitlementPrefix + entitlement.ProviderEntitlementId,
            JsonSerializer.SerializeToElement(entitlement, json.AccessEntitlementFact))));
        rows.AddRange(facts.GroupMembers.Select(member => new PopulationRow(
            MemberPrefix + Pair(member.GroupProviderSubjectId, member.MemberProviderSubjectId),
            JsonSerializer.SerializeToElement(member, json.AccessGroupMemberFact))));
        rows.AddRange(facts.Assignments.Select(assignment => new PopulationRow(
            AssignmentPrefix + Pair(assignment.PrincipalProviderSubjectId,
                assignment.ProviderEntitlementId),
            JsonSerializer.SerializeToElement(assignment, json.AccessAssignmentFact))));
        SnapshotRows.Sort(rows);
        return rows;
    }

    public static (AccessPopulationHeader Header, AccessPopulationFacts Facts) Read(
        PopulationSnapshot snapshot) => Read((snapshot ?? throw new ArgumentNullException(nameof(snapshot))).Rows);

    /// <summary>Reads the header and complete facts from verified rows, inline or chunked.</summary>
    public static (AccessPopulationHeader Header, AccessPopulationFacts Facts) Read(
        IEnumerable<PopulationRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var json = ComplianceCoreJsonContext.Default;
        AccessPopulationHeader? header = null;
        var principals = new List<AccessPrincipalFact>();
        var entitlements = new List<AccessEntitlementFact>();
        var members = new List<AccessGroupMemberFact>();
        var assignments = new List<AccessAssignmentFact>();
        foreach (var row in rows)
        {
            if (row.Key == HeaderKey)
                header = row.Content.Deserialize(json.AccessPopulationHeader);
            else if (row.Key.StartsWith(PrincipalPrefix, StringComparison.Ordinal))
                principals.Add(row.Content.Deserialize(json.AccessPrincipalFact)!);
            else if (row.Key.StartsWith(EntitlementPrefix, StringComparison.Ordinal))
                entitlements.Add(row.Content.Deserialize(json.AccessEntitlementFact)!);
            else if (row.Key.StartsWith(MemberPrefix, StringComparison.Ordinal))
                members.Add(row.Content.Deserialize(json.AccessGroupMemberFact)!);
            else if (row.Key.StartsWith(AssignmentPrefix, StringComparison.Ordinal))
                assignments.Add(row.Content.Deserialize(json.AccessAssignmentFact)!);
            else
                throw new SnapshotContentException("The population snapshot holds an unknown row kind.");
        }
        return (header ?? throw new SnapshotContentException(
            "The population snapshot has no header."), new AccessPopulationFacts(principals,
            entitlements, members, assignments));
    }

    /// <summary>A collision-free key for an ordered pair of provider IDs.</summary>
    static string Pair(string left, string right) => Convert.ToHexStringLower(SHA256.HashData(
        Encoding.UTF8.GetBytes(left + "\0" + right)));
}
