using Badger.Features.Work.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Commitments.Models;

public sealed record FrozenCommitmentMutation(CommitmentAuthorityHeader Header, ImmutableContentRef Change, ImmutableContentRef Authority);
