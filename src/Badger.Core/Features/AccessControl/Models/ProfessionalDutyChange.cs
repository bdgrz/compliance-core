using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.NamedRecords.Processes;
namespace Badger.Features.AccessControl.Models;

/// <summary>A verified accepted change with the designation owner it was found on, or the reason it is not verified.</summary>
sealed record ProfessionalDutyChange(FirmProfessionalDutyDesignation? Owner,
    ProfessionalDutyChangeAccepted? Accepted, ProfessionalDutyChangeIntent? Intent,
    VerifiedFirmProfessionalDutyAssertion? Evidence, RequestError? Error)
{
    public static ProfessionalDutyChange Failed(RequestError error) => new(null, null, null, null, error);
}
