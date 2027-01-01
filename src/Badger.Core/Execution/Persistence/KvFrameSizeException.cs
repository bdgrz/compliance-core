using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Tenants.Processes;
using Badger.Features.Providers.Projections;
namespace Badger.Execution.Persistence;

/// <summary>A KV operation exceeds the application's storage operation cap.</summary>
sealed class KvFrameSizeException(long operationBytes)
    : Exception("A key/value operation exceeds the 65,535-byte storage operation limit.")
{
    public long OperationBytes { get; } = operationBytes;
}
