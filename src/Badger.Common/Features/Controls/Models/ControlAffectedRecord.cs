using Cntryl.Portia;
namespace Badger.Features.Controls.Models;

public sealed record ControlAffectedRecord(Uuid TenantId, string Context, string RecordType,
    Uuid RecordId, Uuid? VersionId, string Reason);
