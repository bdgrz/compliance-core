using System.Globalization;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
namespace Badger.Execution.Persistence;

/// <summary>A complete attributed batch was rejected before its append session opened.</summary>
sealed class EventFrameSizeException(long operationBytes, int maximumBytes = ushort.MaxValue)
    : Exception(maximumBytes == ushort.MaxValue
        ? "An attributed event exceeds the 65,535-byte storage operation limit."
        : $"An attributed event exceeds the {maximumBytes.ToString(CultureInfo.InvariantCulture)}-byte storage operation limit.")
{
    public long OperationBytes { get; } = operationBytes;
    public int MaximumBytes { get; } = maximumBytes;
}
