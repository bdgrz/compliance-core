using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.TechnologyInventory.Aggregates;
namespace Badger.Features.Artifacts.Models;

/// <summary>
/// An opaque, short-lived delivery location for verified content. Callers must not parse the location.
/// </summary>
public sealed record ArtifactDelivery(ArtifactContentReference Content, Uri Location, DateTimeOffset ExpiresAt);
