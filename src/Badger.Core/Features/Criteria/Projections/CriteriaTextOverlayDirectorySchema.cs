using Cntryl.Portia;
using Badger.Features.Criteria.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.Criteria.Projections;

static class CriteriaTextOverlayDirectorySchema
{
    public static readonly KvDirectory<CriteriaTextOverlayRevision, Uuid> Overlays = new(
        "criteria_text_overlays",
        ComplianceCoreJsonContext.Default.CriteriaTextOverlayRevision,
        static revision => Key(revision.EditionId, revision.Identifier),
        static id => [id.ToString()], []);

    public static Uuid Key(Uuid editionId, string identifier) =>
        Uuid.CreateVersion5(editionId, "criteria-text-overlay:" + identifier);
}
