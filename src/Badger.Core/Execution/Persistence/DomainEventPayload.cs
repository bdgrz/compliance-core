using System.Text.Json;
using Cntryl.Portia;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Readers;
namespace Badger.Execution.Persistence;

/// <summary>Measures concrete business payloads; the store checks attributed envelopes separately.</summary>
static class DomainEventPayload
{
    public const int MaximumBytes = 48 * 1024;

    public static int Size(DomainEvent ev)
    {
        ArgumentNullException.ThrowIfNull(ev);
        var metadata = ComplianceCoreJsonMetadata.Default.GetTypeInfo(ev.GetType())
            ?? throw new InvalidOperationException("A domain event requires concrete generated JSON metadata.");
        return JsonSerializer.SerializeToUtf8Bytes(ev, metadata).Length;
    }
}
