using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cntryl.Portia;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Examinations.History;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Snapshots.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.AuditPackages.Tests;

public sealed class SelectedSnapshotSourceEnvelopeTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShouldPreserveExactLegacyLogicalBytesGivenSelectedFamilyWithoutBusinessBlobs(bool close)
    {
        // Arrange
        var source = Encoding.UTF8.GetBytes("bdgrz.snapshot.source.test.v1\0{\"events\":[]}");
        using var capture = SnapshotSourceCapture.Begin(Uuid.CreateVersion4());
        var logical = Convert.ToHexStringLower(SnapshotSourceCapture.HashData(source));
        Assert.True(capture.TryGet(logical, out var original));

        // Act
        Capture(close, logical, source, []);
        Assert.True(capture.TryGet(logical, out var result));

        // Assert
        Assert.Equal(original!.Blob, result!.Blob);
        Assert.Equal(source, File.ReadAllBytes(result.Path));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShouldRetainLogicalPreimageAndDeduplicatedVerifiedBytesGivenSelectedFamilyBodies(bool close)
    {
        // Arrange
        var source = Encoding.UTF8.GetBytes("bdgrz.snapshot.source.test.v1\0{\"events\":[1]}");
        var bytes = Encoding.UTF8.GetBytes("{\"narrative\":\"Exact selected business bytes\"}");
        var reference = new ImmutableContentRef(Uuid.CreateVersion4(), Convert.ToHexStringLower(SHA256.HashData(bytes)),
            bytes.LongLength, "application/json", "source-business-test.v1");
        using var capture = SnapshotSourceCapture.Begin(Uuid.CreateVersion4());
        var logical = Convert.ToHexStringLower(SnapshotSourceCapture.HashData(source));

        // Act
        Capture(close, logical, source, [new(reference, bytes), new(reference, bytes)]);
        Assert.True(capture.TryGet(logical, out var result));
        var physical = File.ReadAllBytes(result!.Path);
        using var document = JsonDocument.Parse(physical);
        var blob = Assert.Single(document.RootElement.GetProperty("content_blobs").EnumerateArray());

        // Assert
        Assert.Equal(logical, document.RootElement.GetProperty("logical_content_sha256").GetString());
        Assert.Equal(source, Convert.FromBase64String(document.RootElement.GetProperty("source_base64").GetString()!));
        Assert.Equal(bytes, Convert.FromBase64String(blob.GetProperty("base64").GetString()!));
        Assert.Equal(result.Blob.Sha256, Convert.ToHexStringLower(SHA256.HashData(physical)));
        Assert.Equal(result.Blob.Bytes, physical.LongLength);
        Assert.Equal(close ? "application/vnd.bdgrz.type-ii-close-snapshot-source.v1+json" :
            "application/vnd.bdgrz.finding-snapshot-source.v1+json", result.Blob.MediaType);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShouldRefuseMismatchedBusinessBlobGivenSelectedSourceEnvelope(bool close)
    {
        // Arrange
        var source = Encoding.UTF8.GetBytes("bdgrz.snapshot.source.test.v1\0{\"events\":[]}");
        byte[] bytes = [1, 2];
        var reference = new ImmutableContentRef(Uuid.CreateVersion4(), Convert.ToHexStringLower(SHA256.HashData(bytes)),
            2, "application/json", "source-business-test.v1");
        using var capture = SnapshotSourceCapture.Begin(Uuid.CreateVersion4());
        var logical = Convert.ToHexStringLower(SnapshotSourceCapture.HashData(source));

        // Act
        var failure = Assert.Throws<ImmutableContentIntegrityException>(() =>
            Capture(close, logical, source, [new(reference, [2, 1])]));

        // Assert
        Assert.NotEmpty(failure.Message);
        Assert.True(capture.TryGet(logical, out var preserved));
        Assert.Equal(source, File.ReadAllBytes(preserved!.Path));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShouldPreserveLogicalSourcePayloadGivenIgnoredSelectedPhysicalBytes(bool close)
    {
        // Arrange
        using var json = JsonDocument.Parse("{\"exact\":true}");
        var eventId = Uuid.CreateVersion4();
        var payload = json.RootElement.Clone();
        byte[] body = [1, 2];
        var reference = new ImmutableContentRef(Uuid.CreateVersion4(), Convert.ToHexStringLower(SHA256.HashData(body)),
            2, "application/json", "source-business-test.v1");
        var blob = new SnapshotSourceContentBlob(reference, body);
        var finding = new FindingTypeIBaselineSourceEvent(eventId, 1, 1, DateTimeOffset.UnixEpoch, "finding", payload);
        var operating = new TypeIIPeriodCloseNativeSource(new NativeFactReference(new EventStreamAddress("tenant", "area", "owner"),
            eventId, 1), "operating", new string('a', 64), payload);
        object before = close ? operating : finding;
        object after = close ? operating with { PhysicalContentBlobs = [blob] } : finding with { ContentBlobs = [blob] };

        // Act
        var original = JsonSerializer.SerializeToUtf8Bytes(before, ComplianceCoreJsonMetadata.Default.GetTypeInfo(before.GetType())!);
        var captured = JsonSerializer.SerializeToUtf8Bytes(after, ComplianceCoreJsonMetadata.Default.GetTypeInfo(after.GetType())!);

        // Assert
        Assert.Equal(original, captured);
        Assert.DoesNotContain("content_blobs", Encoding.UTF8.GetString(captured), StringComparison.Ordinal);
    }

    static void Capture(bool close, string logical, byte[] source, IReadOnlyList<SnapshotSourceContentBlob> blobs)
    {
        if (close)
            SnapshotSourceCapture.TypeIIClose(logical, source, blobs);
        else
            SnapshotSourceCapture.Finding(logical, source, blobs);
    }
}
