using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Risks.Models;

public sealed record RiskDraftDirectoryIdentity(RiskDraftAuthorityHeader Header, ImmutableContentRef Content,
    long NativeSequence, NativeFactReference Source);
