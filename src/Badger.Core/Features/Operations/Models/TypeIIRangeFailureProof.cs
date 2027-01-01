using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Operations.Models;

/// <summary>
///     Proof that the calendar refused a range: the frozen intent and the calendar authorization of another period
///     that overlapped it. The rejection receiver verifies it against the calendar before it rejects anything.
/// </summary>
public sealed record TypeIIRangeFailureProof(ImmutableContentRef Intent, NativeFactReference Conflicting)
{
    /// <summary>Schema of the content written to the immutable store.</summary>
    public const string Schema = "type-i-i-range-failure-proof.v1";
}
