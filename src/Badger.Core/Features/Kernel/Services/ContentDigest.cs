using System.Security.Cryptography;
using System.Text.Json;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.Kernel.Services;

/// <summary>SHA-256 content digests rendered as lowercase hexadecimal.</summary>
public static class ContentDigest
{
    /// <summary>Digest of raw bytes.</summary>
    public static string Sha256(ReadOnlySpan<byte> content) => Convert.ToHexStringLower(SHA256.HashData(content));

    /// <summary>Digest of the value serialized with the source-generated serializer context.</summary>
    public static string Sha256(object value, Type type)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(type);
        var info = ComplianceCoreJsonMetadata.Default.GetTypeInfo(type)
            ?? throw new InvalidOperationException($"No serialization metadata is registered for {type.FullName}.");
        return Sha256(JsonSerializer.SerializeToUtf8Bytes(value, info));
    }

    /// <summary>Digest of the value serialized with the source-generated serializer context.</summary>
    public static string OfJson<T>(T value) where T : notnull => Sha256(value, typeof(T));
}
