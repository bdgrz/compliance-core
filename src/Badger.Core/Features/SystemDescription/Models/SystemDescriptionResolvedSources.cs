using Badger.Features.Snapshots.Projections;
using Badger.Features.Proofs.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.SystemDescription.Models;

public sealed record SystemDescriptionResolvedSources(SystemDescriptionScope Scope,
    IReadOnlyList<SystemDescriptionSourceReference> Sources, ImmutableContentRef Proof);
