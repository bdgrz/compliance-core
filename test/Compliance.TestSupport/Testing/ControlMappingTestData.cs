using Bdgrz.Compliance.Features.Criteria.Models;
using Bdgrz.Compliance.Features.Criteria.Services;
using Cntryl.Portia;

namespace Bdgrz.Compliance.Tests.Testing;

static class ControlMappingTestData
{
    public static CriteriaCatalog TestCatalog()
    {
        var currentEdition = Uuid.CreateVersion5(Uuid.Empty, "mapping-test-current");
        var nextEdition = Uuid.CreateVersion5(Uuid.Empty, "mapping-test-next");
        const string focusIdentifier = "bdgrz:focus:cc6.1-access";
        CriteriaCatalogEdition Edition(Uuid id, string label) => new(id, "tsc", label,
            DateTimeOffset.UnixEpoch, true, "Test coverage.", "https://example.com",
            "identifiers_and_original_summaries", []);
        IEnumerable<Criterion> Entries(Uuid id) =>
        [
            new(id, "CC6.1", "CC6.1", "security", "criterion", null, "Access is protected."),
            new(id, "CC6.2", "CC6.2", "security", "criterion", null, "Accounts are approved."),
            new(id, focusIdentifier, null, "security", "point_of_focus", "CC6.1",
                "Access software restricts access."),
        ];
        return new CriteriaCatalog([Edition(currentEdition, "current"), Edition(nextEdition, "next")],
            Entries(currentEdition).Concat(Entries(nextEdition)).ToArray());
    }
}
