using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Retention.Commands;
using Badger.Features.Retention.Models;
namespace Badger.Features.Retention.Projections;

/// <summary>The exact current artifact, availability, and classification used for disclosure.</summary>
public sealed record ArtifactDisclosureSourceSnapshot(
    ArtifactRetentionSource Source,
    ulong Position,
    long ArtifactRevision,
    long ContentLength,
    string ArtifactState,
    string HandlingClass,
    long HandlingPolicyRevision);
