using Cntryl.Portia;
using Badger.Features.Programs.Readers;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.SystemDescription.Models;

/// <summary>Persists the exact approved version's examination snapshot binding.</summary>
public sealed record SystemDescriptionBoundBody(
    Uuid TenantId,
    Uuid ProgramId,
    Uuid SystemDescriptionId,
    long AggregateRevision,
    SystemDescriptionBindingView Binding,
    DateTimeOffset OccurredAt);
