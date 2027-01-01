using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
namespace Badger.Features.Operations.Models;

/// <summary>
///     The complete, attributed amendment frozen at admission. The apply step derives the new period state from it
///     and the period as it is then; nothing is re-read from the request.
/// </summary>
public sealed record TypeIIPeriodAmendmentChange(DateOnly PeriodStart, DateOnly PeriodEnd, string Reason,
    Uuid ActorMemberId, string ActorDisplay, DateTimeOffset AmendedAt)
{
    /// <summary>Schema of the content written to the immutable store.</summary>
    public const string Schema = "type-ii-period-amendment-change.v1";
}
