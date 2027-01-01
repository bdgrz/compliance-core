using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.Processes.Processes;

/// <summary>Durable CAS store for process records.</summary>
public interface IProcessRecordStore
{
    /// <summary>Reads the current record, or null when none exists.</summary>
    Task<ProcessRecord?> ReadAsync(ProcessKey key, CancellationToken ct = default);

    /// <summary>Creates the record when absent and returns the stored record either way.</summary>
    Task<ProcessRecord> CreateIfAbsentAsync(ProcessRecord record, CancellationToken ct = default);

    /// <summary>Replaces the record when its stored version equals <paramref name="expectedVersion"/>.</summary>
    /// <exception cref="ProcessConcurrencyException">The stored version differs or the record is missing.</exception>
    Task<ProcessRecord> ReplaceAsync(ProcessRecord record, long expectedVersion, CancellationToken ct = default);

    /// <summary>Keys of non-terminal records of one kind due at or before <paramref name="dueBefore"/>.</summary>
    Task<IReadOnlyList<ProcessKey>> ScanPendingAsync(string processKind, DateTimeOffset dueBefore, int limit,
        CancellationToken ct = default);
}
