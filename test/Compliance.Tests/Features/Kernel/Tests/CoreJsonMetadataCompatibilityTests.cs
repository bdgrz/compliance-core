using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Bdgrz.Compliance.Features.Evidence.Commands;
using Bdgrz.Compliance.Features.Kernel.Services;
using Bdgrz.Compliance.Features.MethodologyTemplates.Events;
using Bdgrz.Compliance.Features.MethodologyTemplates.Models;
using Bdgrz.Compliance.Features.NativeOperations.Models;
using Bdgrz.Compliance.Features.Proofs.Models;
using Cntryl.Portia;

namespace Bdgrz.Compliance.Tests.Features.Kernel.Tests;

public sealed class CoreJsonMetadataCompatibilityTests
{
    static readonly Uuid First = Uuid.Parse("11111111-1111-4111-8111-111111111111", CultureInfo.InvariantCulture);
    static readonly Uuid Second = Uuid.Parse("22222222-2222-4222-8222-222222222222", CultureInfo.InvariantCulture);
    static readonly Uuid Third = Uuid.Parse("33333333-3333-4333-8333-333333333333", CultureInfo.InvariantCulture);

    [Fact]
    public void ShouldResolveMetadataGivenDurableIntentTypes()
    {
        // Arrange
        Type[] types =
        [
            typeof(MethodologyTemplateCreationIntent),
            typeof(Bdgrz.Compliance.Features.Examinations.Commands.OpenExamination),
            typeof(ChangeArtifactHandlingClass),
            typeof(Bdgrz.Compliance.Features.Readiness.Commands.DecideTypeIEntryV3),
            typeof(Bdgrz.Compliance.Features.Risks.Commands.RaiseRiskReassessmentTrigger),
            typeof(Bdgrz.Compliance.Features.Workforce.Commands.LinkPersonToMember),
            typeof(Bdgrz.Compliance.Features.PolicyDistribution.Commands.SetAcknowledgementWording),
            typeof(Bdgrz.Compliance.Features.Readiness.Commands.RecordReadinessAssessment),
            typeof(Bdgrz.Compliance.Features.TechnologyInventory.Commands.ClassifyInformationAsset),
        ];

        // Act
        var metadata = types.Select(ComplianceCoreJsonMetadata.Default.GetTypeInfo).ToArray();

        // Assert
        Assert.All(metadata, info => Assert.NotNull(info));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShouldSerializeConflictProofsGivenCurrentOrLegacyCreation(bool legacy)
    {
        // Arrange
        var source = new EventStreamAddress("realm", "methodology", "name");
        var required = new ImmutableContentRef(First, new string('a', 64), 7, "application/json", "required.v1");
        SourceFactProof<T> Proof<T>(Uuid eventId) where T : DomainEvent =>
            new(source, eventId, 2, 3, "event.v1", new string('b', 64), required, 4, 5);
        object proofs = legacy
            ? new MethodologyTemplateLegacyCreationConflictProofs(Proof<MethodologyTemplateNameClaimed>(First),
                Proof<MethodologyTemplateCreated>(Second))
            : new MethodologyTemplateCreationConflictProofs(Proof<MethodologyTemplateNameClaimed>(First),
                Proof<MethodologyTemplateCreatedV4>(Second));
        var type = proofs.GetType();

        // Act
        var bytes = JsonSerializer.SerializeToUtf8Bytes(proofs, type, ComplianceCoreJsonMetadata.Default);
        var restored = JsonSerializer.Deserialize(bytes, type, ComplianceCoreJsonMetadata.Default);
        using var document = JsonDocument.Parse(bytes);

        // Assert
        Assert.Equal(proofs, restored);
        Assert.Equal(First.ToString(), document.RootElement.GetProperty("claim").GetProperty("event_id").GetString());
        Assert.Equal(Second.ToString(), document.RootElement.GetProperty("existing_creation").GetProperty("event_id").GetString());
        Assert.Equal(ContentDigest.Sha256(bytes), ContentDigest.Sha256(proofs, type));
    }

    [Fact]
    public void ShouldResolveMetadataGivenEveryPublicCommandContract()
    {
        // Arrange
        var commands = typeof(Bdgrz.Compliance.Features.Examinations.Commands.ConfirmExaminationDates).Assembly
            .GetTypes()
            .Where(type => type.IsPublic && !type.IsAbstract && !type.ContainsGenericParameters &&
                type.Namespace?.EndsWith(".Commands", StringComparison.Ordinal) == true &&
                typeof(IRequestBase).IsAssignableFrom(type))
            .ToArray();

        // Act
        var missing = commands.Where(type => ComplianceCoreJsonMetadata.Default.GetTypeInfo(type) is null)
            .Select(type => type.FullName).ToArray();

        // Assert
        Assert.NotEmpty(commands);
        Assert.Empty(missing);
    }

    [Fact]
    public void ShouldResolveMetadataGivenExaminationClosureDigest()
    {
        // Arrange
        var closure = new Bdgrz.Compliance.Features.Examinations.Models.ExaminationClosure(First, Second, Third);

        // Act
        var digest = AuthoredIntentDigest.Compute(closure);

        // Assert
        Assert.Equal("663201ad07bc81558c423d9193c880339fa4b93731a3e5da88cb0dd3fe46b2b6", digest);
        Assert.NotEqual(digest, AuthoredIntentDigest.Compute(closure with { OutcomeId = First }));
    }

    [Fact]
    public void ShouldDistinguishExaminationDateIntentsGivenChangedEvidence()
    {
        // Arrange
        var request = new Bdgrz.Compliance.Features.Examinations.Commands.ConfirmExaminationDates(
            First, Second, Third, First, 3,
            new Bdgrz.Compliance.Features.Examinations.Models.ExaminationDates(null, null, null), "evidence-a");

        // Act
        var digest = AuthoredIntentDigest.Compute(request);

        // Assert
        Assert.Equal(digest, AuthoredIntentDigest.Compute(request with { }));
        Assert.NotEqual(digest, AuthoredIntentDigest.Compute(request with { EvidenceReference = "evidence-b" }));
    }

    [Fact]
    public void ShouldPreserveCanonicalIntentBytesGivenMethodologyTemplateCreation()
    {
        // Arrange
        var intent = new MethodologyTemplateCreationIntent(First, Second, "Controls", "Security", Third);
        const string expected = """
            {"command_id":"11111111-1111-4111-8111-111111111111","template_id":"22222222-2222-4222-8222-222222222222","name":"Controls","purpose":"Security","created_by":"33333333-3333-4333-8333-333333333333"}
            """;

        // Act
        var json = JsonSerializer.Serialize(intent, typeof(MethodologyTemplateCreationIntent), ComplianceCoreJsonMetadata.Default);
        var digest = ContentDigest.OfJson(intent);

        // Assert
        Assert.Equal(expected, json);
        Assert.Equal("4c61489db81ab8661489ca3a9a7017499412864bfbfd5585d03b0d38de422a5e", digest);
    }

    [Fact]
    public void ShouldComputeCanonicalDigestGivenArtifactHandlingIntent()
    {
        // Arrange
        var intent = new ChangeArtifactHandlingClass(First, Second, Third, 7, "restricted", "Sensitive");

        // Act
        var digest = AuthoredIntentDigest.Compute(intent);

        // Assert
        Assert.Equal("4aef374217c4053315b42b23692a3cd32ba2596d7985f41ae7eb27c290c09a7f", digest);
        Assert.NotEqual(digest, AuthoredIntentDigest.Compute(intent with { Rationale = "Changed" }));
    }

    [Fact]
    public void ShouldUseCallerOptionsGivenCompositeContextInResolverChain()
    {
        // Arrange
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.TypeInfoResolverChain.Insert(0, ComplianceCoreJsonMetadata.Default);
        options.MakeReadOnly();

        // Act
        var info = options.GetTypeInfo<UnitResult>();
        var json = JsonSerializer.Serialize(new UnitResult(), info);

        // Assert
        Assert.Same(options, info.Options);
        Assert.Equal("{}", json);
    }
}
