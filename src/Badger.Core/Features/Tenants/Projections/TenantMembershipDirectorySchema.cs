using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Tenants.Projections;

/// <summary>
///     The shared tenant-membership directory schema, used by both the read and write sides. Routed
///     per tenant (see <see cref="TenantMembershipDirectoryKeys" />), so identity is just the member's
///     UserId — TenantId is already implied by which tenant's route a row lives in.
/// </summary>
static class TenantMembershipDirectorySchema
{
    public static readonly KvDirectoryIndex<TenantMembershipView> ByUser = new(
        "by_user", 1, static membership => [membership.UserId.ToString()]);

    public static readonly KvDirectory<TenantMembershipView, Uuid> Directory = new(
        "tenant-memberships",
        ComplianceCoreJsonContext.Default.TenantMembershipView,
        static membership => membership.UserId,
        static userId => [userId.ToString()],
        [ByUser]);
}
