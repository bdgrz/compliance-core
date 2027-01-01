using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
namespace Badger.Features.Examinations.History;

/// <summary>
/// A bounded rolling commitment to the actual ordered payloads and immutable metadata identity seen by replay.
/// Save attribution is stamped after RaiseEvent and is checked on selected actual facts, not mixed into this cut.
/// </summary>
static class ExaminationEngagementReplayDigest
{
    public static string Empty { get; } = new('0', 64);

    public static string Append(string previous, DomainEvent fact)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Add(hash, Encoding.UTF8.GetBytes(previous));
        Add(hash, Encoding.UTF8.GetBytes(Badger.Features.SourceFacts.History.EventKind.Of(fact)));
        Add(hash, JsonSerializer.SerializeToUtf8Bytes(fact,
            ComplianceCoreJsonMetadata.Default.GetTypeInfo(fact.GetType())!));
        var metadata = fact.Metadata;
        Add(hash, Encoding.UTF8.GetBytes(metadata.EventId.ToString()));
        Add(hash, Encoding.UTF8.GetBytes(metadata.AggregateId.ToString()));
        Add(hash, Encoding.UTF8.GetBytes(metadata.AggregateVersion.ToString(CultureInfo.InvariantCulture)));
        Add(hash, Encoding.UTF8.GetBytes(metadata.OccurredOn.ToString("O", CultureInfo.InvariantCulture)));
        Add(hash, [metadata.IsAudit ? (byte)1 : (byte)0]);
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    static void Add(IncrementalHash hash, ReadOnlySpan<byte> bytes)
    {
        Span<byte> length = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(length, bytes.Length);
        hash.AppendData(length);
        hash.AppendData(bytes);
    }
}
