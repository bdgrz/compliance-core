using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Artifacts.Models;

/// <summary>
/// Identifies immutable artifact content inside exactly one tenant by its lowercase SHA-256 digest and length.
/// </summary>
public sealed record ArtifactContentReference(Uuid TenantId, string Sha256, long Length);
