using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.Exports.Aggregates;
using Bdgrz.Compliance.Features.Exports.Events;
using Bdgrz.Compliance.Features.Exports.Models;
using Cntryl.Portia;
using Cntryl.Portia.Testing;

namespace Bdgrz.Compliance.Tests.Features.Exports.Tests;

public sealed class ClientExportJsonCompatibilityTests
{
    const string LegacyContentDigest = "8f96342d02535086816ce518bda0062883eb145020f13c8413abe8669bd83b6c";

    [Fact]
    public void ShouldPreserveLegacyDigestBytesGivenExportState()
    {
        // Arrange
        var snapshotId = Id(1);
        var recordId = Id(2);
        var artifactIds = new[] { Id(3), Id(4) };
        var engagementId = Id(5);
        var packageId = Id(6);
        var content = LegacyContent();
        var attempt = new ClientExportBuildAttemptView(recordId, 1, "built", artifactIds[0], new string('d', 64),
            null, artifactIds[1], 0, 1, snapshotId, new string('a', 64), recordId, "member", DateTimeOffset.UnixEpoch);
        var explicitActorAttempt = attempt with
        {
            CompletedByActor = ActorReference.ForSystemProcess("export-worker", "Export worker"),
        };
        var delivery = new ClientExportAttestDeliveryView(engagementId, packageId, new string('c', 64),
            "delivered", "reason", "recipient", "reference", recordId, "member", DateTimeOffset.UnixEpoch);

        // Act
        var contentBytes = JsonSerializer.SerializeToUtf8Bytes(content, CompatibilityJsonContext.Get<ClientExportContent>());
        var attemptBytes = JsonSerializer.SerializeToUtf8Bytes(attempt, CompatibilityJsonContext.Get<ClientExportBuildAttemptView>());
        var explicitActorAttemptBytes = JsonSerializer.SerializeToUtf8Bytes(explicitActorAttempt,
            CompatibilityJsonContext.Get<ClientExportBuildAttemptView>());
        var deliveryBytes = JsonSerializer.SerializeToUtf8Bytes(delivery, CompatibilityJsonContext.Get<ClientExportAttestDeliveryView>());

        // Assert
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(content), contentBytes);
        Assert.Equal(LegacyContentDigest, Convert.ToHexStringLower(SHA256.HashData(contentBytes)));
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(attempt), attemptBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(explicitActorAttempt), explicitActorAttemptBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(delivery), deliveryBytes);
    }

    [Fact]
    public void ShouldAcceptBuildGivenRetainedLegacyRequestDigest()
    {
        // Arrange
        var tenant = Id(7);
        var exportId = Id(8);
        var actor = Id(9);
        var requestedAt = DateTimeOffset.UnixEpoch;
        var content = LegacyContent();
        var state = new ClientExportView(tenant, exportId, "requested", 1, content, LegacyContentDigest,
            actor, "member", requestedAt, [], [], null, false, actor, "member", requestedAt);
        var retained = new ClientExportRequested(tenant, exportId, 1, actor, state, requestedAt);
        var export = new AggregateScenario<ClientExport>(new ClientExport(tenant, exportId))
            .Given(retained).Aggregate;
        var build = new ClientExportBuildResultContent(Id(10), 1, "built", Id(11), new string('d', 64),
            null, Id(12), 0, 1, content.SourceSnapshotId, content.SourceSnapshotSha256);

        // Act
        var result = export.RecordBuildResult(1, build, actor, "member", requestedAt.AddMinutes(1));

        // Assert
        Assert.Null(result);
        Assert.Equal(2, export.Revision);
        Assert.Equal("built", export.Current!.Status);
        Assert.Equal(LegacyContentDigest, export.Current.ContentSha256);
        Assert.Equal(build.AttemptId, Assert.Single(export.Current.BuildAttempts).AttemptId);
    }

    static ClientExportContent LegacyContent() => new("engagement_collaboration", "zip", "archive", Id(1),
        new string('a', 64), 1,
        [new("evidence_artifact", Id(2), 3, new string('b', 64), "withheld", "withheld_retention",
            "Preserved for audit", [Id(3), Id(4)])],
        [new(Id(5), Id(6), new string('c', 64), 7)]);

    static Uuid Id(int value) => Uuid.Parse($"{value:D8}-1111-4111-8111-{value:D12}",
        CultureInfo.InvariantCulture);
}
