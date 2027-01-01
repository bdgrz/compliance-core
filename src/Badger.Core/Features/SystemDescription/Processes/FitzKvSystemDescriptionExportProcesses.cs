using System.Text;
using System.Text.Json;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Projections;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Cntryl.Fitz;
using Cntryl.Portia;
namespace Badger.Features.SystemDescription.Processes;

/// <summary>One tenant route atomically binds the process key and root command id before any attempt runs.</summary>
sealed class FitzKvSystemDescriptionExportProcesses(IKvClient client) : ISystemDescriptionExportProcesses
{
    public async Task<SystemDescriptionExportProcessRecord?> ReadAsync(Uuid tenant, Uuid processId, Uuid commandId, CancellationToken ct)
    {
        await using var tx = await client.BeginAsync(Route(tenant), KvMode.ReadOnly, ct).ConfigureAwait(false);
        var command = await tx.GetAsync(CommandKey(commandId), ct).ConfigureAwait(false);
        if (command is KvFound { Value: var commandBytes })
            processId = Uuid.Parse(Encoding.UTF8.GetString(commandBytes.Span), System.Globalization.CultureInfo.InvariantCulture);
        var row = await tx.GetAsync(Key(processId), ct).ConfigureAwait(false);
        if (row is not KvFound { Value: var rowBytes })
        {
            if (command is KvFound)
                throw new ImmutableContentIntegrityException("An export command index has no owning process.");
            return null;
        }
        var result = Parse(rowBytes.Span);
        if (result.TenantId != tenant || result.ProcessId != processId)
            throw new ImmutableContentIntegrityException("The export process belongs to another tenant or process identity.");
        return result;
    }
    public async Task<Result<SystemDescriptionExportProcessRecord>> AcceptIfAbsentAsync(SystemDescriptionExportProcessRecord candidate, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await using var tx = await client.BeginAsync(Route(candidate.TenantId), KvMode.ReadWrite, ct).ConfigureAwait(false);
                var command = await tx.GetAsync(CommandKey(candidate.Binding.LogicalId), ct).ConfigureAwait(false);
                if (command is KvFound { Value: var commandBytes } &&
                    Encoding.UTF8.GetString(commandBytes.Span) != candidate.ProcessId.ToString())
                    return Conflict();
                var found = await tx.GetAsync(Key(candidate.ProcessId), ct).ConfigureAwait(false);
                if (found is KvFound { Value: var foundBytes })
                {
                    var existing = Parse(foundBytes.Span);
                    return existing.Binding == candidate.Binding && existing.ProgramId == candidate.ProgramId && existing.DescriptionId == candidate.DescriptionId
                        ? Result<SystemDescriptionExportProcessRecord>.Success(existing) : Conflict();
                }
                if (command is KvFound)
                    throw new ImmutableContentIntegrityException("A bound export command lost its owning technical process.");
                var accepted = candidate with { Revision = 1 };
                await tx.InsertAsync(Key(candidate.ProcessId), JsonSerializer.SerializeToUtf8Bytes(accepted,
                    ComplianceCoreJsonContext.Default.SystemDescriptionExportProcessRecord), ct).ConfigureAwait(false);
                await tx.InsertAsync(CommandKey(candidate.Binding.LogicalId), Encoding.UTF8.GetBytes(candidate.ProcessId.ToString()), ct).ConfigureAwait(false);
                await tx.CommitAsync(KvDurability.Sync, ct).ConfigureAwait(false);
                return Result<SystemDescriptionExportProcessRecord>.Success(accepted);
            }
            catch (KvException exception) when (attempt < 4 && FitzKvProcessRecordStore.IsIsolationConflict(exception))
            {
                // Re-read the single-route authority after the competing admission.
            }
        }
    }
    public async Task<Result<SystemDescriptionExportProcessRecord>> ReplaceAsync(SystemDescriptionExportProcessRecord expected,
        SystemDescriptionExportProcessRecord replacement, CancellationToken ct)
    {
        if (replacement.Binding != expected.Binding || replacement.TenantId != expected.TenantId || replacement.ProgramId != expected.ProgramId ||
            replacement.DescriptionId != expected.DescriptionId || replacement.ProcessId != expected.ProcessId || replacement.Intent != expected.Intent)
            return Conflict();
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await using var tx = await client.BeginAsync(Route(expected.TenantId), KvMode.ReadWrite, ct).ConfigureAwait(false);
                var found = await tx.GetAsync(Key(expected.ProcessId), ct).ConfigureAwait(false);
                if (found is not KvFound { Value: var foundBytes })
                    throw new ImmutableContentUnavailableException("The admitted export process is not readable yet.");
                var current = Parse(foundBytes.Span);
                if (current.Binding != expected.Binding || current.Intent != expected.Intent)
                    return Conflict();
                if (current.State is "completed" or "failed")
                    return Result<SystemDescriptionExportProcessRecord>.Success(current);
                if (current.Revision != expected.Revision)
                    return Result<SystemDescriptionExportProcessRecord>.Failure(new RequestError(RequestErrorKind.Conflict, "The technical export attempt changed; retry the original operation.", true));
                var replaced = replacement with { Revision = current.Revision + 1 };
                await tx.PutAsync(Key(expected.ProcessId), JsonSerializer.SerializeToUtf8Bytes(replaced,
                    ComplianceCoreJsonContext.Default.SystemDescriptionExportProcessRecord), ct).ConfigureAwait(false);
                await tx.CommitAsync(KvDurability.Sync, ct).ConfigureAwait(false);
                return Result<SystemDescriptionExportProcessRecord>.Success(replaced);
            }
            catch (KvException exception) when (attempt < 4 && FitzKvProcessRecordStore.IsIsolationConflict(exception))
            {
                // Unknown or concurrent attempts recover from their persisted forward state.
            }
        }
    }
    static string Route(Uuid tenant) => $"kv://bdgrz/system-description-export-processes/{tenant}";
    static byte[] Key(Uuid id) => Encoding.UTF8.GetBytes("e/" + id);
    static byte[] CommandKey(Uuid id) => Encoding.UTF8.GetBytes("c/" + id);
    static SystemDescriptionExportProcessRecord Parse(ReadOnlySpan<byte> bytes)
    {
        SystemDescriptionExportProcessRecord record;
        try
        {
            record = JsonSerializer.Deserialize(bytes, ComplianceCoreJsonContext.Default.SystemDescriptionExportProcessRecord)
                ?? throw new ImmutableContentIntegrityException("An export process cannot be empty.");
        }
        catch (JsonException)
        {
            throw new ImmutableContentIntegrityException("The export process contains malformed persisted technical state.");
        }
        if (record.TenantId == Uuid.Empty || record.ProgramId == Uuid.Empty || record.DescriptionId == Uuid.Empty || record.ProcessId == Uuid.Empty ||
            record.Binding is null || record.Intent is null || record.Intent.Schema != SystemDescriptionExportIntent.Schema ||
            record.Binding.Realm != record.TenantId.ToString() || record.Revision < 1 || record.Attempts < 0 ||
            record.State is not ("accepted" or "running" or "completed" or "failed") ||
            record.State == "completed" && (record.Output is null || record.OperationResult is null) ||
            record.State == "failed" && string.IsNullOrWhiteSpace(record.FailureCode))
            throw new ImmutableContentIntegrityException("The export process has another exact identity, state or immutable input.");
        return record;
    }
    static Result<SystemDescriptionExportProcessRecord> Conflict() => Result<SystemDescriptionExportProcessRecord>.Failure(new RequestError(RequestErrorKind.Conflict,
        "The export identity is already bound to another exact owner, actor or authored intent."));
}
