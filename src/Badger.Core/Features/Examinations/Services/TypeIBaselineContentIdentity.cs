using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Examinations.Services;

static class TypeIBaselineContentIdentity
{
    const string Domain = "bdgrz.snapshot.manifest.type_i_baseline.v3\0";
    const string CoverageDomain = "bdgrz.snapshot.coverage.type_i_baseline.v1\0";

    public static (string Json, string Digest) Manifest(TypeIBaselinePreview preview)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream,
                   new JsonWriterOptions { Encoder = JavaScriptEncoder.Default }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("format_version", 3);
            writer.WriteString("kind", "type_i_baseline");
            writer.WriteString("tenant_id", preview.TenantId.ToString());
            writer.WriteString("program_id", preview.ProgramId.ToString());
            writer.WriteString("examination_engagement_id", preview.ExaminationEngagementId.ToString());
            writer.WritePropertyName("sources");
            writer.WriteStartArray();
            foreach (var source in preview.Sources.OrderBy(static source => source.Kind,
                         StringComparer.Ordinal).ThenBy(static source => source.RecordId.ToString(),
                         StringComparer.Ordinal))
            {
                writer.WriteStartObject();
                writer.WriteString("kind", source.Kind);
                writer.WriteString("record_id", source.RecordId.ToString());
                writer.WriteString("version_id", source.VersionId.ToString());
                writer.WriteNumber("revision", source.Revision);
                writer.WriteString("content_sha256", source.ContentSha256);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            if (preview.SourceContentManifest is { } publication)
            {
                writer.WritePropertyName("source_content_manifest");
                writer.WriteStartObject();
                writer.WriteString("schema", publication.Schema);
                writer.WriteString("sha256", publication.Sha256);
                writer.WriteNumber("bytes", publication.Bytes);
                writer.WriteEndObject();
            }
            writer.WritePropertyName("blockers");
            writer.WriteStartArray();
            foreach (var blocker in preview.Blockers.Select(static value =>
                         value.Normalize(NormalizationForm.FormC)).OrderBy(static value => value,
                         StringComparer.Ordinal))
                writer.WriteStringValue(blocker);
            writer.WriteEndArray();
            writer.WritePropertyName("source_coverage");
            writer.WriteStartArray();
            foreach (var coverage in preview.SourceCoverage.OrderBy(static coverage =>
                         coverage.Family, StringComparer.Ordinal))
            {
                writer.WriteStartObject();
                writer.WriteString("family", coverage.Family);
                writer.WriteNumber("record_count", coverage.RecordCount);
                writer.WriteString("content_sha256", coverage.ContentSha256);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WritePropertyName("scope_differences");
            writer.WriteStartArray();
            foreach (var difference in preview.ScopeDifferences.Select(static value =>
                         value.Normalize(NormalizationForm.FormC)).OrderBy(static value => value,
                         StringComparer.Ordinal))
                writer.WriteStringValue(difference);
            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        var bytes = stream.ToArray();
        var domain = Encoding.UTF8.GetBytes(Domain);
        var material = new byte[domain.Length + bytes.Length];
        domain.CopyTo(material, 0);
        bytes.CopyTo(material, domain.Length);
        return (Encoding.UTF8.GetString(bytes),
            Convert.ToHexStringLower(SnapshotSourceCapture.HashData(material)));
    }

    public static TypeIBaselineSourceCoverage Coverage(string family,
        IReadOnlyList<TypeIBaselineSourceReference> sources)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream,
                   new JsonWriterOptions { Encoder = JavaScriptEncoder.Default }))
        {
            writer.WriteStartObject();
            writer.WriteString("family", family.Normalize(NormalizationForm.FormC));
            writer.WritePropertyName("sources");
            writer.WriteStartArray();
            foreach (var source in sources.OrderBy(static source => source.Kind,
                         StringComparer.Ordinal).ThenBy(static source => source.RecordId.ToString(),
                         StringComparer.Ordinal))
            {
                writer.WriteStartObject();
                writer.WriteString("kind", source.Kind);
                writer.WriteString("record_id", source.RecordId.ToString());
                writer.WriteString("version_id", source.VersionId.ToString());
                writer.WriteNumber("revision", source.Revision);
                writer.WriteString("content_sha256", source.ContentSha256);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        var prefix = Encoding.UTF8.GetBytes(CoverageDomain);
        var bytes = stream.ToArray();
        var material = new byte[prefix.Length + bytes.Length];
        prefix.CopyTo(material, 0);
        bytes.CopyTo(material, prefix.Length);
        return new TypeIBaselineSourceCoverage(family, sources.Count,
            Convert.ToHexStringLower(SnapshotSourceCapture.HashData(material)));
    }
}
