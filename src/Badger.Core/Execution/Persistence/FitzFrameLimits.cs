using System.Text;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Cntryl.Portia;
namespace Badger.Execution.Persistence;

static class FitzFrameLimits
{
    // Criteria and platform-access owners store small facts. This also bounds attribution and route,
    // which are attached after the aggregate's business-payload check.
    public const int SmallEventMaximumBytes = 16 * 1024;

    // The application keeps a 65,535-byte operation cap, including route metadata.
    // Fitz 4 encodes these extension-free operation payloads inside its larger Wire 3 frames.
    public static void CheckEvent(EventStreamAddress stream, int envelopeBytes)
    {
        var size = (long)envelopeBytes + Encoding.UTF8.GetByteCount(stream.ToString()) + 26;
        if (size > ushort.MaxValue)
            throw new EventFrameSizeException(size);
    }

    public static void CheckSmallEvent(EventStreamAddress stream, int envelopeBytes)
    {
        var size = (long)envelopeBytes + Encoding.UTF8.GetByteCount(stream.ToString()) + 26;
        if (size > SmallEventMaximumBytes)
            throw new EventFrameSizeException(size, SmallEventMaximumBytes);
    }

    public static void CheckKv(string route, long operationBytesWithoutRoute)
    {
        var size = operationBytesWithoutRoute + Encoding.UTF8.GetByteCount(route);
        if (size > ushort.MaxValue)
            throw new KvFrameSizeException(size);
    }
}
