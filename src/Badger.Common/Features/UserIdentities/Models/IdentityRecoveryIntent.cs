using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
namespace Badger.Features.UserIdentities.Models;

/// <summary>
///     The immutable candidate frozen when the recovery challenge is claimed: both proofs were verified, only
///     non-bearer provenance is retained, and a later challenge can never rewrite it.
/// </summary>
public sealed record IdentityRecoveryIntent(DurableIntentHeader Header, Uuid ChallengeId, Uuid AccountId,
    Uuid OldIdentityId, Uuid ReplacementIdentityId, string OldProvider, string OldSubject, string ReplacementProvider,
    string ReplacementSubject, ImmutableContentRef EmailProofProvenance, ImmutableContentRef ReplacementProofProvenance)
{
    /// <summary>Schema of the frozen intent content.</summary>
    public const string Schema = "identity-recovery-intent.v1";
}
