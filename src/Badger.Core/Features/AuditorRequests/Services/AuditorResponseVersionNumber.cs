using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.AuditorRequests.Services;

static class AuditorResponseVersionNumber
{
    public static bool TryGet(long value, out int version)
    {
        version = 0;
        if (value is <= 0 or > int.MaxValue)
            return false;
        version = (int)value;
        return true;
    }
}
