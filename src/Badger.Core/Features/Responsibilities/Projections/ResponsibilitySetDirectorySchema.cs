using Cntryl.Portia;
using Badger.Features.Providers.Projections;
using Badger.Features.Responsibilities.Models;
namespace Badger.Features.Responsibilities.Projections;

static class ResponsibilitySetDirectorySchema
{
    public static readonly KvDirectory<ResponsibilitySetView, Uuid> Sets = new(
        "responsibility_sets", ComplianceCoreJsonContext.Default.ResponsibilitySetView,
        static set => set.SetId, static id => [id.ToString()], []);
}
