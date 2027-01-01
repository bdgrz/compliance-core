using Cntryl.Portia;
namespace Badger.Features.Remediation.Models;

/// <summary>One exact revision of a record covered by a product-rule waiver.</summary>
public sealed record WaiverScopeRecord(string RecordType, Uuid RecordId, long Revision);
