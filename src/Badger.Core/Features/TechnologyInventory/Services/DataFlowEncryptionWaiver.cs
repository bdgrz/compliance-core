using System.Globalization;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Models;
using Cntryl.Portia;
namespace Badger.Features.TechnologyInventory.Services;

/// <summary>
///     Asks the waiver owner whether a data flow version's exception reference is an approved, unrevoked and unexpired
///     waiver of the encryption rule for exactly that version. Any other text is not an approval.
/// </summary>
public static class DataFlowEncryptionWaiver
{
    public const string Rule = "data_flow_encryption";
    public const string RecordType = "data_flow";

    public static async ValueTask<bool> AppliesAsync(IAggregateReader reader, Uuid tenantId, Uuid dataFlowId,
        long revision, string? exceptionReference, DateTimeOffset at, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(reader);
        if (!Uuid.TryParse(exceptionReference?.Trim(), CultureInfo.InvariantCulture, out var waiverId) ||
            waiverId == Uuid.Empty)
            return false;
        var waiver = await reader.HydrateAsync(new Waiver(tenantId, waiverId), ct).ConfigureAwait(false);
        return waiver.Covers(Rule, [new WaiverScopeRecord(RecordType, dataFlowId, revision)], at);
    }
}
