using Badger.Features.Work.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Boundaries.Models;

public sealed record FrozenBoundaryMutation(BoundaryAuthorityHeader Header, ImmutableContentRef Change, ImmutableContentRef Authority);
