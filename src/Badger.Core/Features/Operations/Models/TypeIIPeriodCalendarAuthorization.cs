using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AttestRecords.Commands;
namespace Badger.Features.Operations.Models;

/// <summary>
///     The exact calendar reservation a period holds: the operation that was authorized and the calendar's own
///     reservation generation. A release never names anything else.
/// </summary>
public sealed record TypeIIPeriodCalendarAuthorization(Uuid AuthorizationId, long Generation);
