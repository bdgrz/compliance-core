using System.Text.Json;
using System.Text.Json.Nodes;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.Examinations.Models;
using Bdgrz.Compliance.Features.Operations.Handlers;
using Bdgrz.Compliance.Features.Remediation.Models;
using Cntryl.Portia;

namespace Bdgrz.Compliance.Tests.Features.Applications.Tests;

public sealed class CompatibilityJsonContextTests
{
    [Fact]
    public void ShouldPreserveExistingCursorJsonGivenGeneratedMetadata()
    {
        // Arrange
        var cursor = new ApplicationRelationshipPaging.RelationshipCursorPayload(
            "tenant", "application", "actor", 50, 2, 3, "fingerprint");

        // Act
        var json = JsonSerializer.Serialize(cursor,
            CompatibilityJsonContext.Get<ApplicationRelationshipPaging.RelationshipCursorPayload>());

        // Assert
        Assert.Equal("{\"TenantId\":\"tenant\",\"ApplicationId\":\"application\",\"ActorId\":\"actor\",\"Limit\":50,\"Offset\":2,\"VisibleRelationshipRevision\":3,\"VisibleRowsFingerprint\":\"fingerprint\"}", json);
        Assert.Equal(cursor, JsonSerializer.Deserialize(json,
            CompatibilityJsonContext.Get<ApplicationRelationshipPaging.RelationshipCursorPayload>()));
    }

    [Fact]
    public void ShouldPreserveLegacyBytesGivenFindingAndOpeningInputs()
    {
        // Arrange
        var id = Uuid.Empty;
        var finding = new FindingContentIdentityFactory.FindingSourceContent(id, id, id, 1,
            new FindingSource("manual", null, null, "source"), "title", "description", "high",
            "scope", id, new DateOnly(2026, 1, 2), null, "open", [new FindingLink("risk", "r")],
            [], [], [], [], new ActorReference("member", "id", "name"),
            new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero));
        var opening = new StartTypeIIObservationPeriodHandler.OpeningManifest(id, id, id, id, id, 1,
            "plan", id, "baseline", id, "outcome", id, "description", [], []);
        var plan = new TypeIIPlanContent(id, id, "snapshot", id, new DateOnly(2026, 1, 2),
            new DateOnly(2026, 2, 2), "firm", ["security"], id, id, [], [], [], [], []);
        IEnumerable<string[]> rows = new[] { new[] { "a", "b" }, new[] { "c", "d" } };
        var node = JsonNode.Parse("{\"content\":{\"version\":1},\"prior\":null}")!.AsObject();

        // Act and assert: compare against the prior default serializer byte representation.
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(finding),
            JsonSerializer.SerializeToUtf8Bytes(finding, CompatibilityJsonContext.Get<FindingContentIdentityFactory.FindingSourceContent>()));
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(opening),
            JsonSerializer.SerializeToUtf8Bytes(opening, CompatibilityJsonContext.Get<StartTypeIIObservationPeriodHandler.OpeningManifest>()));
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(plan),
            JsonSerializer.SerializeToUtf8Bytes(plan, CompatibilityJsonContext.Get<TypeIIPlanContent>()));
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(rows),
            JsonSerializer.SerializeToUtf8Bytes(rows, CompatibilityJsonContext.Get<IEnumerable<string[]>>()));
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(node),
            JsonSerializer.SerializeToUtf8Bytes(node, CompatibilityJsonContext.Get<JsonObject>()));
    }
}
