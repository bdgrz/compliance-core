using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Models;
using Badger.Features.AccessReviews.Processes;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.AccessReviews.Services;

/// <summary>Shared pieces of the five item writes: root provenance and the append-time guard of the item owner.</summary>
static class AccessReviewItemWrites
{
    /// <summary>The provenance of a root item operation on the item's own stream.</summary>
    public static OperationProvenance Provenance(AccessReviewItemRead read, Uuid commandId, string commandKind,
        ActorReference actor, long expectedRevision, string intentDigest, DateTimeOffset now) =>
        AccessReviewEffects.Root(commandId, commandKind, read.Item.Stream, actor, expectedRevision, intentDigest, now);

    /// <summary>The not-found refusal every item write uses.</summary>
    public static RequestError ItemNotFound() => new(RequestErrorKind.NotFound, "The review item was not found.");
}
