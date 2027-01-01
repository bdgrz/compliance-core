using Badger.Features.Work.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Changes.Models;

public sealed record FrozenSignificantChangeMutation(SignificantChangeAuthorityHeader Header,
    ImmutableContentRef Body, ImmutableContentRef Change, SignificantChangeMutation Mutation,
    SignificantChangeView? Before, SignificantChangeView After);
