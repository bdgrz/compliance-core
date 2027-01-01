using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Operations.Models;

/// <summary>Immutable discovery identity of a period after its opening is applied; this row is not current lifecycle state.</summary>
public sealed record ObservationPeriodIdentity(Uuid TenantId, Uuid ProgramId, Uuid ObservationPeriodId, DateTimeOffset OpenedAt);
