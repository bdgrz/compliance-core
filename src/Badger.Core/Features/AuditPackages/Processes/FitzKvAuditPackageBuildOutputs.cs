using System.Globalization;
using System.Text;
using System.Text.Json;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditPackages.Contracts;
using Badger.Features.AuditPackages.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Cntryl.Fitz;
using Cntryl.Portia;
namespace Badger.Features.AuditPackages.Processes;

/// <summary>Durable insert-if-absent checkpoint before the successful result receiver can be dispatched.</summary>
sealed class FitzKvAuditPackageBuildOutputs(IKvClient client) : IAuditPackageBuildOutputs
{
    public async Task<AuditPackageBuildOutputRecord?> ReadAsync(Uuid tenantId, Uuid buildId, CancellationToken ct)
    {
        await using var tx = await client.BeginAsync(Route(tenantId, buildId), KvMode.ReadOnly, ct).ConfigureAwait(false);
        var found = await tx.GetAsync(Key(buildId), ct).ConfigureAwait(false);
        if (found is not KvFound { Value: var bytes })
            return null;
        var output = Parse(bytes.Span);
        if (output.TenantId != tenantId || output.BuildId != buildId)
            throw new ImmutableContentIntegrityException("A build checkpoint differs from its exact tenant or logical build.");
        return output;
    }

    public async Task<AuditPackageBuildOutputRecord> PublishIfAbsentAsync(AuditPackageBuildOutputRecord output,
        CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await using var tx = await client.BeginAsync(Route(output.TenantId, output.BuildId), KvMode.ReadWrite,
                    ct).ConfigureAwait(false);
                var found = await tx.GetAsync(Key(output.BuildId), ct).ConfigureAwait(false);
                if (found is KvFound { Value: var bytes })
                {
                    var existing = Parse(bytes.Span);
                    await tx.RollbackAsync(ct).ConfigureAwait(false);
                    if (existing != output)
                        throw new ImmutableContentIntegrityException("A logical build cannot publish a different source or archive.");
                    return existing;
                }
                await tx.InsertAsync(Key(output.BuildId), JsonSerializer.SerializeToUtf8Bytes(output,
                    ComplianceCoreJsonContext.Default.AuditPackageBuildOutputRecord), ct).ConfigureAwait(false);
                await tx.CommitAsync(KvDurability.Sync, ct).ConfigureAwait(false);
                return output;
            }
            catch (KvException exception) when (attempt < 4 && FitzKvProcessRecordStore.IsIsolationConflict(exception))
            {
                // Retry the route-lock transaction; no checkpoint was published.
            }
        }
    }

    static string Route(Uuid tenantId, Uuid buildId) =>
        $"kv://bdgrz/audit-package-build-outputs/{tenantId}-{buildId.ToString("N", CultureInfo.InvariantCulture)[..2]}";
    static byte[] Key(Uuid buildId) => Encoding.UTF8.GetBytes("b/" + buildId);
    static AuditPackageBuildOutputRecord Parse(ReadOnlySpan<byte> bytes) => JsonSerializer.Deserialize(bytes,
        ComplianceCoreJsonContext.Default.AuditPackageBuildOutputRecord)
        ?? throw new ImmutableContentIntegrityException("A successful build checkpoint cannot be empty.");
}
