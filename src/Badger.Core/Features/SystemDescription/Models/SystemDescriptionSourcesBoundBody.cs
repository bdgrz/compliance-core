using Cntryl.Portia;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.SystemDescription.Models;

/// <summary>Persists exact source reconciliation on a new immutable draft version.</summary>
public sealed record SystemDescriptionSourcesBoundBody(
    Uuid TenantId,
    Uuid ProgramId,
    Uuid SystemDescriptionId,
    long AggregateRevision,
    SystemDescriptionVersionView Version,
    DateTimeOffset OccurredAt);
