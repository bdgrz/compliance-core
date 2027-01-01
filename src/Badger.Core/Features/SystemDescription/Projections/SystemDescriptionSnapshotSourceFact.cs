using Badger.Features.SourceFacts.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.SystemDescription.Projections;

public sealed record SystemDescriptionSnapshotSourceFact(NativeFactReference Fact, string EventKind, string PayloadSha256);
