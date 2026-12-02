using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Bdgrz.Compliance.Features.Evidence.Commands;
using Bdgrz.Compliance.Features.Kernel.Services;
using Cntryl.Portia;

namespace Bdgrz.Compliance.Tests.Features.Kernel.Tests;

public sealed class GeneratedDigestMetadataTests
{
    [Fact]
    public void ShouldPreserveCanonicalBytesGivenGeneratedMetadataForNestedIntent()
    {
        // Arrange
        var at = new DateTimeOffset(2026, 10, 23, 12, 0, 0, TimeSpan.Zero);
        var intent = new DigestFallbackProbe("A<B> & C", at, 1.2300m,
            [new("one", null), new("line\nbreak", "x")], null);
        const string expected = """
            {"display_name":"A\u003CB\u003E \u0026 C","occurred_at":"2026-10-23T12:00:00.0000000Z","amount":1.23,"entries":[{"name":"one","note":null},{"name":"line\nbreak","note":"x"}],"optional_note":null}
            """;
        const string expectedSha256 = "41e45c4b298a349fa8ee11a0eda121daaf15c92c3742e7ceec0dace43dd419f7";
        var options = new JsonSerializerOptions(ComplianceCoreJsonMetadata.Default.Options)
        {
            TypeInfoResolver = ComplianceCoreJsonMetadata.Resolver,
            WriteIndented = false,
        };
        options.Converters.Add(new UtcDateTimeOffsetJsonConverter());
        options.Converters.Add(new G29DecimalJsonConverter());
        options.MakeReadOnly();

        // Act
        var info = options.GetTypeInfo<DigestFallbackProbe>();
        var json = Encoding.UTF8.GetString(JsonSerializer.SerializeToUtf8Bytes(intent, info));
        var digest = AuthoredIntentDigest.Compute(intent);
        var equivalent = AuthoredIntentDigest.Compute(intent with
        {
            OccurredAt = at.ToOffset(TimeSpan.FromHours(-7)),
            Amount = 1.23m,
        });

        // Assert
        Assert.Null(ComplianceCoreJsonContext.Default.GetTypeInfo(typeof(DigestFallbackProbe)));
        Assert.Null(ComplianceCoreAdditionalJsonContext.Default.GetTypeInfo(typeof(DigestFallbackProbe)));
        Assert.NotNull(PortiaJsonMetadata.Resolver.GetTypeInfo(typeof(DigestFallbackProbe), options));
        Assert.Same(options, info.Options);
        Assert.Equal(expected, json);
        Assert.Equal(expectedSha256, digest);
        Assert.Equal(expectedSha256, equivalent);
    }

    [Fact]
    public void ShouldPreserveRequestDigestGivenGeneratedMetadataOutsideComplianceContexts()
    {
        // Arrange
        var intent = new ChangeArtifactHandlingClass(
            Uuid.Parse("11111111-1111-4111-8111-111111111111", CultureInfo.InvariantCulture),
            Uuid.Parse("22222222-2222-4222-8222-222222222222", CultureInfo.InvariantCulture),
            Uuid.Parse("33333333-3333-4333-8333-333333333333", CultureInfo.InvariantCulture),
            7, "restricted", "Sensitive");
        const string expected = """
            {"command_id":"11111111-1111-4111-8111-111111111111","tenant_id":"22222222-2222-4222-8222-222222222222","artifact_id":"33333333-3333-4333-8333-333333333333","expected_revision":7,"handling_class":"restricted","rationale":"Sensitive"}
            """;
        const string expectedSha256 = "4aef374217c4053315b42b23692a3cd32ba2596d7985f41ae7eb27c290c09a7f";

        // Act
        var json = JsonSerializer.Serialize(intent, typeof(ChangeArtifactHandlingClass), ComplianceCoreJsonMetadata.Default);
        var contentDigest = ContentDigest.OfJson(intent);
        var authoredDigest = AuthoredIntentDigest.Compute(intent);

        // Assert
        Assert.Null(ComplianceCoreJsonContext.Default.GetTypeInfo(typeof(ChangeArtifactHandlingClass)));
        Assert.Null(ComplianceCoreAdditionalJsonContext.Default.GetTypeInfo(typeof(ChangeArtifactHandlingClass)));
        Assert.NotNull(PortiaJsonMetadata.Resolver.GetTypeInfo(typeof(ChangeArtifactHandlingClass), ComplianceCoreJsonMetadata.Options));
        Assert.Equal(expected, json);
        Assert.Equal(expectedSha256, contentDigest);
        Assert.Equal(expectedSha256, authoredDigest);
    }
}
