using Cntryl.Portia;
using Badger.Features.AttestRecords.Commands;
namespace Badger.Features.AuditorRequests.Models;

/// <summary>Submitted responses and governed delivery/disposition receipts.</summary>
public sealed record AuditorRequestResponseView(Uuid TenantId, Uuid ProgramId, Uuid AuditorRequestResponseId, Uuid AuditorRequestId, string Status, DateTimeOffset SubmittedAt, Uuid? ArtifactId);
