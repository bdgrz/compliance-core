using Cntryl.Portia;
using Badger.Features.AttestRecords.Commands;
namespace Badger.Features.AttestRecords.Models;

/// <summary>Required record package manifest and delivery readiness.</summary>
public sealed record OwnAttestRecordPackageView(Uuid TenantId, Uuid ProgramId, Uuid OwnAttestRecordPackageId, string Status, long Revision, DateTimeOffset UpdatedAt, Uuid? ManifestId);
