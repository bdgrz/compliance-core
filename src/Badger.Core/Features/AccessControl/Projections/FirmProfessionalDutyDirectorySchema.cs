using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
namespace Badger.Features.AccessControl.Projections;

static class FirmProfessionalDutyDirectorySchema
{
    public static readonly KvDirectoryIndex<FirmProfessionalDutyDesignationView> ByOwner = new(
        "by_designation_owner", 1,
        static designation => [KeyOf(designation).ToString()]);

    /// <summary>Current view of every designation owner, keyed by the owner identity (subject, duty, scope).</summary>
    public static readonly KvDirectory<FirmProfessionalDutyDesignationView, Uuid> Designations = new(
        "firm-professional-duties-by-owner",
        ComplianceCoreJsonContext.Default.FirmProfessionalDutyDesignationView,
        static designation => KeyOf(designation),
        static owner => [owner.ToString()],
        [ByOwner]);

    static Uuid KeyOf(FirmProfessionalDutyDesignationView designation) =>
        FirmProfessionalDutyDesignation.IdentityOf(designation.UserId, designation.Duty, designation.TenantId);
}
