using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Handlers;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
namespace Badger.Features.Kernel.Services;

/// <summary>
/// Computes a SHA-256 digest of the authored fields in declaration order. The JSON uses wire property names,
/// normalizes timestamps to UTC, and formats decimals as G29. Renaming types or members preserves the digest
/// when the wire names and encoded values stay the same.
/// </summary>
public static class AuthoredIntentDigest
{
    static readonly ConcurrentDictionary<IJsonTypeInfoResolver, JsonSerializerOptions> Options = new();

    /// <summary>Computes the lowercase SHA-256 hex digest of an intent using Compliance JSON metadata.</summary>
    public static string Compute<T>(T intent) where T : notnull => Compute(intent, ComplianceCoreJsonMetadata.Resolver);

    /// <summary>Computes the digest using the serialization metadata of <paramref name="resolver"/>.</summary>
    public static string Compute<T>(T intent, IJsonTypeInfoResolver resolver) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(resolver);
        var options = Options.GetOrAdd(resolver, CreateOptions);
        var info = options.GetTypeInfo<T>();
        return ContentDigest.Sha256(JsonSerializer.SerializeToUtf8Bytes(intent, info));
    }

    static JsonSerializerOptions CreateOptions(IJsonTypeInfoResolver resolver)
    {
        var options = new JsonSerializerOptions(ComplianceCoreJsonMetadata.Default.Options)
        {
            TypeInfoResolver = resolver,
            WriteIndented = false
        };
        options.Converters.Add(new UtcDateTimeOffsetJsonConverter());
        options.Converters.Add(new G29DecimalJsonConverter());
        options.MakeReadOnly();
        return options;
    }
}
