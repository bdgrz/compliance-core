using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Examinations.Models;

/// <summary>Exact source references and unresolved issues shown before baseline confirmation.</summary>
public sealed record TypeIBaselinePreview(
    Uuid TenantId,
    Uuid ProgramId,
    Uuid ExaminationEngagementId,
    IReadOnlyList<TypeIBaselineSourceReference> Sources,
    IReadOnlyList<string> Blockers,
    IReadOnlyList<string> ScopeDifferences)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ImmutableContentRef? SourceContentManifest { get; init; }

    public IReadOnlyList<TypeIBaselineSourceCoverage> SourceCoverage { get; init; } = [];

    public string CanonicalManifest => TypeIBaselineContentIdentity.Manifest(this).Json;

    public string ContentSha256 => TypeIBaselineContentIdentity.Manifest(this).Digest;

    public static TypeIBaselinePreview Create(Uuid tenantId, Uuid programId,
        Uuid examinationEngagementId, IReadOnlyList<TypeIBaselineSourceReference> sources,
        IReadOnlyList<string>? blockers = null, IReadOnlyList<string>? scopeDifferences = null,
        IReadOnlyList<TypeIBaselineSourceCoverage>? sourceCoverage = null) =>
        new(tenantId, programId, examinationEngagementId,
            Array.AsReadOnly(sources?.ToArray() ?? []),
            Array.AsReadOnly(blockers?.ToArray() ?? []),
            Array.AsReadOnly(scopeDifferences?.ToArray() ?? []))
        {
            SourceCoverage = Array.AsReadOnly(sourceCoverage?.ToArray() ?? []),
        };
}
