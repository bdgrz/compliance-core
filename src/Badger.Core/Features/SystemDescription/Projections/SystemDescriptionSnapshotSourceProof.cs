using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Models;
namespace Badger.Features.SystemDescription.Projections;

/// <summary>Exact authoritative native source cut used to freeze a complete description source-version population.</summary>
public sealed record SystemDescriptionSnapshotSourceProof(SystemDescriptionScope Scope,
    IReadOnlyList<SystemDescriptionSourceReference> Sources, IReadOnlyList<SystemDescriptionSnapshotSourceFact> Facts);
