using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Projections;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceFacts.Services;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Workforce.Models;
namespace Badger.Features.SourceFacts.Readers;

/// <summary>
/// Backend-internal reader that captures one committed global cut and then reads required native facts at or below
/// it. It never appends and grants no authority; it is not a new broker snapshot guarantee.
/// </summary>
public interface IAuthoritativeSnapshotReader
{
    /// <summary>Captures the exclusive global frontier from an unfiltered global read. Zero is a valid frontier.</summary>
    /// <exception cref="SourceFactVerificationException">The broker did not report a watermark.</exception>
    Task<SnapshotCapture> CaptureAsync(CancellationToken ct = default);

    /// <summary>
    /// Scans one global selector from <paramref name="cursor"/> (or the beginning) until coverage reaches the cut,
    /// keeping only records of <paramref name="tenantScope"/> with a global position below the cut.
    /// </summary>
    /// <exception cref="SourceFactVerificationException">
    /// Coverage is incomplete: a filtered or missing relevant record, a snapshot older than the cut, a cursor from
    /// another selector, or a record without offsets.
    /// </exception>
    Task<SnapshotReadResult> ReadAtAsync(SnapshotSelector selector, string tenantScope, AuthoritativeReadCut cut,
        SnapshotCursor? cursor = null, CancellationToken ct = default);
}
