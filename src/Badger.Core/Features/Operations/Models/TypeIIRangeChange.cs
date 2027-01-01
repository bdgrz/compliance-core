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
using Badger.Features.Operations.Aggregates;
namespace Badger.Features.Operations.Models;

/// <summary>A verified accepted opening or amendment with the period owner it was found on, or why it is not verified.</summary>
sealed record TypeIIRangeChange(Uuid TenantId, TypeIIPeriod? Period, DomainEvent? Accepted, long AcceptedRevision,
    TypeIIRangeIntent? Intent, RequestError? Error)
{
    public static TypeIIRangeChange Failed(RequestError error) => new(Uuid.Empty, null, null, 0, null, error);
}
