using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Projections;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Microsoft.Extensions.Configuration;
namespace Badger.Features.Content.Models;

/// <summary>Versioned persistent AES keys; retain old versions for every supported original-result replay.</summary>
public sealed class ProtectedResponseKeyRing
{
    readonly Dictionary<string, byte[]> _keys;
    internal string? ActiveKeyVersionId { get; }

    /// <summary>Copies configured key material without exposing it through diagnostic record formatting.</summary>
    public ProtectedResponseKeyRing(string? activeKeyVersionId, IReadOnlyDictionary<string, byte[]> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        if (activeKeyVersionId is not null)
            ValidateVersion(activeKeyVersionId);
        _keys = [with(StringComparer.Ordinal)];
        foreach (var (version, key) in keys)
        {
            ValidateVersion(version);
            if (key is null || key.Length != 32)
                throw new InvalidOperationException("Every protected response key must contain exactly 32 bytes.");
            _keys.Add(version, (byte[])key.Clone());
        }
        if (activeKeyVersionId is not null && !_keys.ContainsKey(activeKeyVersionId))
            throw new InvalidOperationException("The active protected response key version is not configured.");
        ActiveKeyVersionId = activeKeyVersionId;
    }

    /// <summary>Reads ProtectedResponses:ActiveKeyVersionId and base64 values under ProtectedResponses:Keys.</summary>
    public static ProtectedResponseKeyRing FromConfiguration(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var keys = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var entry in configuration.GetSection("ProtectedResponses:Keys").GetChildren())
        {
            try
            {
                keys.Add(entry.Key, Convert.FromBase64String(entry.Value ?? string.Empty));
            }
            catch (FormatException)
            {
                throw new InvalidOperationException("A protected response key is not valid base64.");
            }
        }
        return new ProtectedResponseKeyRing(configuration["ProtectedResponses:ActiveKeyVersionId"], keys);
    }

    internal byte[]? Key(string version) => _keys.TryGetValue(version, out var key) ? key : null;

    static void ValidateVersion(string value)
    {
        if (value.Length is < 1 or > 128 || value.Any(static c =>
                !(char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.')))
            throw new InvalidOperationException("A protected response key version must be a bounded opaque identifier.");
    }
}
