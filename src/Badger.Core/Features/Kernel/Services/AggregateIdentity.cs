using System.Buffers.Binary;
using System.Text;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Kernel.Services;

/// <summary>Deterministic UUIDv5 aggregate identities over typed, length-prefixed parts.</summary>
public static class AggregateIdentity
{
    /// <summary>Identity namespace for all aggregate identities.</summary>
    public static readonly Uuid Namespace = Uuid.Parse("9a7caa76-7d3a-5a9c-9370-7f2d9cc2ecf8",
        System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Creates the identity of an owner type and its string or <see cref="Uuid"/> parts.</summary>
    public static Uuid Create(string ownerType, params object[] parts) =>
        Uuid.CreateVersion5(Namespace, Encode(ownerType, parts));

    /// <summary>Encodes the owner type and parts: strings as 4-byte big-endian length plus UTF-8, UUIDs as 16 bytes.</summary>
    public static byte[] Encode(string ownerType, params object[] parts)
    {
        ArgumentNullException.ThrowIfNull(ownerType);
        ArgumentNullException.ThrowIfNull(parts);
        using var buffer = new MemoryStream();
        WriteString(buffer, ownerType);
        foreach (var part in parts)
        {
            switch (part)
            {
                case string text:
                    WriteString(buffer, text);
                    break;
                case Uuid id:
                    buffer.Write(id.ToGuid().ToByteArray(bigEndian: true));
                    break;
                default:
                    throw new ArgumentException(
                        $"Unsupported identity part type '{part?.GetType().FullName ?? "null"}'.", nameof(parts));
            }
        }

        return buffer.ToArray();
    }

    static void WriteString(MemoryStream buffer, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        var length = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, bytes.Length);
        buffer.Write(length);
        buffer.Write(bytes);
    }
}
