using Bdgrz.Compliance.Features.MethodologyTemplates.Models;
using Cntryl.Portia;

namespace Bdgrz.Compliance.Tests.Testing;

static class MethodologyTemplateTestData
{
    public static MethodologyTemplateContent Content(string summary) => new(
        "SOC 2 starter methodology", "Original control procedures for firm use.", "soc2",
        [new("cc6-1-access-review", "control", "Review privileged access",
            summary, [new(Uuid.CreateVersion4(), "CC6.1")])]);
}
