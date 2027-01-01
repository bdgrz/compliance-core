using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.Applications.Services;

/// <summary>Verifies the frozen import header against the exact native root that admitted it.</summary>
static class ApplicationImportIntentBindings
{
    public static DurableIntentHeader HeaderOf(OperationProvenance operation) =>
        new(operation.RootOperationId, operation.FirstOwner ?? operation.Owner, operation.AffectedOwner,
            operation.ExpectedRevisionOwner, operation.Actor, operation.Episode, operation.OriginalExpectedRevision,
            operation.AuthoredIntentSha256, operation.AcceptedAt);

    public static void Require(DurableIntentHeader header, OperationProvenance root)
    {
        if (header is null || header.RootOperationId != root.RootOperationId || header.FirstOwner != (root.FirstOwner ?? root.Owner) ||
            header.AffectedOwner != root.AffectedOwner || header.ExpectedRevisionOwner != root.ExpectedRevisionOwner ||
            header.OriginalActor != root.Actor || header.Episode != root.Episode ||
            header.OriginalExpectedRevision != root.OriginalExpectedRevision ||
            header.AuthoredIntentSha256 != root.AuthoredIntentSha256 || header.AcceptedAt != root.AcceptedAt)
            throw new ImmutableContentIntegrityException("The frozen import header differs from its exact native first-owner root.");
    }
}
