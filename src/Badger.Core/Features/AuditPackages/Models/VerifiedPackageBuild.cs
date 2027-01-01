using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Projections;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AuditPackages.Aggregates;
using Badger.Features.AuditPackages.Events;
namespace Badger.Features.AuditPackages.Models;

/// <summary>Verified immutable build admission and exact manifest/selection, independent of current source owners.</summary>
public sealed record VerifiedPackageBuild(AuditPackageManifest Owner, AuditPackageBuildRequested Admission,
    PackageBuildIntent Intent, AuditPackageManifestView Manifest, AuditPackageManifestHistorySnapshot History);
