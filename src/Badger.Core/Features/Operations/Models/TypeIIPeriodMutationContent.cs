using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Operations.Models;

/// <summary>Exact immutable close mutation binding the first owner, original command, prior authority and resulting body.</summary>
public sealed record TypeIIPeriodMutationContent(DurableIntentHeader Header, string Kind,
    string? BeforeSha256, ImmutableContentRef After, ImmutableContentRef? SourceProof = null)
{
    public const string Schema = "type-ii-period-mutation.v1";
}
