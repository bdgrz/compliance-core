using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Artifacts.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Models;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.SystemDescription.Processes;

/// <summary>Verified output bound to one exact approved source and original generated metadata; no access ticket is durable.</summary>
public sealed record SystemDescriptionExportOutput(Uuid TenantId, Uuid ProgramId, Uuid DescriptionId, Uuid ProcessId,
    Uuid VersionId, long Version, string Format, string ExportKey, string ContentSha256, ImmutableContentRef SourceContent,
    NativeFactReference VersionSource, NativeFactReference ApprovalSource, ArtifactContentReference Artifact, string MediaType,
    SystemDescriptionExportView Export)
{
    public const string Schema = "system-description-export-output.v1";
}
