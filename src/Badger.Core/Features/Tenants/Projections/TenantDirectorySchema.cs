using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Providers.Projections;
using Badger.Features.Tenants.Models;
namespace Badger.Features.Tenants.Projections;

/// <summary>The shared tenant directory schema, used by both the read and write sides.</summary>
static class TenantDirectorySchema
{
    public static readonly KvDirectory<TenantView, Uuid> Directory = new(
        "tenants-by-id",
        ComplianceCoreJsonContext.Default.TenantView,
        static tenant => tenant.TenantId,
        static tenantId => [tenantId.ToString()],
        []);
}
