using Bdgrz.Compliance.Features.UserIdentities.Services;
using Bdgrz.Compliance.Features.Content.Models;
using Bdgrz.Compliance.Hosting;
using Cntryl.Portia;
using Microsoft.Extensions.Configuration;

namespace Bdgrz.Compliance.Tests.Hosting;

public sealed class ComplianceEnvironmentConfigurationTests
{
    [Fact]
    public void ShouldMapEnvironmentAliasesWithoutOverridingLaterConfigurationGivenConflictingSources()
    {
        // Arrange
        var configuration = new ConfigurationManager();
        configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Cassie:ConnectionString"] = "legacy",
            ["Fitz:Endpoint"] = "legacy-fitz",
        });
        configuration.AddEnvironmentVariables("COMPLIANCE_UNUSED_TEST_PREFIX_");
        configuration.AddCommandLine(["--Fitz:Endpoint=command-line"]);
        configuration.AddComplianceEnvironmentAliases(new Dictionary<string, string?>
        {
            ["CASSIE_CONNECTION_STRING"] = "alias",
            ["FITZ_ENDPOINT"] = "alias-fitz",
            ["COMPLIANCE_AUTHENTICATION_CLIENT_ID"] = "client",
            ["PLATFORM_OPERATORS_USER_IDS_4"] = "operator",
        });
        configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Compliance:Authentication:ClientId"] = "explicit" });

        // Act
        var cassie = configuration["Cassie:ConnectionString"];

        // Assert
        Assert.Equal("alias", cassie);
        Assert.Equal("command-line", configuration["Fitz:Endpoint"]);
        Assert.Equal("explicit", configuration["Compliance:Authentication:ClientId"]);
        Assert.Equal("operator", configuration["PlatformOperators:UserIds:4"]);
    }

    [Fact]
    public void ShouldPreserveLegacySettingsGivenNoNewEnvironmentNames()
    {
        // Arrange
        var configuration = new ConfigurationManager();
        configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Cassie:ConnectionString"] = "legacy" });
        configuration.AddEnvironmentVariables("COMPLIANCE_UNUSED_TEST_PREFIX_");
        configuration.AddComplianceEnvironmentAliases(new Dictionary<string, string?>());

        // Act
        var cassie = configuration["Cassie:ConnectionString"];

        // Assert
        Assert.Equal("legacy", cassie);
    }

    [Fact]
    public void ShouldPreserveKeyIdCaseAndRetiredKeysGivenIndexedAliases()
    {
        // Arrange
        var configuration = new ConfigurationManager();
        configuration.AddEnvironmentVariables("COMPLIANCE_UNUSED_TEST_PREFIX_");
        var secret = Convert.ToBase64String(new byte[32]);
        configuration.AddComplianceEnvironmentAliases(new Dictionary<string, string?>
        {
            ["COMPLIANCE_EMAIL_DELIVERY_ACTIVE_TOKEN_KEY_ID"] = "CurrentKey",
            ["COMPLIANCE_EMAIL_DELIVERY_TOKEN_KEY_ID_0"] = "CurrentKey",
            ["COMPLIANCE_EMAIL_DELIVERY_TOKEN_KEY_VALUE_0"] = secret,
            ["COMPLIANCE_EMAIL_DELIVERY_TOKEN_KEY_ID_1"] = "old-Key",
            ["COMPLIANCE_EMAIL_DELIVERY_TOKEN_KEY_VALUE_1"] = secret,
        });

        // Act
        var keys = EmailChallengeTokenKeys.FromConfiguration(configuration, false);

        // Assert
        Assert.Equal("CurrentKey", keys.ActiveKeyId);
        Assert.True(keys.TryDerive("CurrentKey", Uuid.Empty, Uuid.Empty, "a@example.com", DateTimeOffset.UnixEpoch, out _));
        Assert.True(keys.TryDerive("old-Key", Uuid.Empty, Uuid.Empty, "a@example.com", DateTimeOffset.UnixEpoch, out _));
        Assert.False(keys.TryDerive("currentkey", Uuid.Empty, Uuid.Empty, "a@example.com", DateTimeOffset.UnixEpoch, out _));
    }

    [Fact]
    public void ShouldPreserveProtectedResponseVersionCaseGivenIndexedAliases()
    {
        // Arrange
        var configuration = new ConfigurationManager();
        configuration.AddEnvironmentVariables("COMPLIANCE_UNUSED_TEST_PREFIX_");
        configuration.AddComplianceEnvironmentAliases(new Dictionary<string, string?>
        {
            ["PROTECTED_RESPONSES_ACTIVE_KEY_VERSION_ID"] = "VersionA",
            ["PROTECTED_RESPONSES_KEY_VERSION_ID_0"] = "VersionA",
            ["PROTECTED_RESPONSES_KEY_VALUE_0"] = Convert.ToBase64String(new byte[32]),
        });

        // Act
        var ring = ProtectedResponseKeyRing.FromConfiguration(configuration);

        // Assert
        Assert.NotNull(ring);
        Assert.Equal("VersionA", Assert.Single(configuration.GetSection("ProtectedResponses:Keys").GetChildren()).Key);
    }

    [Theory]
    [InlineData("COMPLIANCE_EMAIL_DELIVERY_TOKEN_KEY_ID_0", "key")]
    [InlineData("COMPLIANCE_EMAIL_DELIVERY_TOKEN_KEY_VALUE_0", "value")]
    public void ShouldRejectIncompleteTokenKeyGivenIndexedAliases(string name, string value)
    {
        // Arrange
        var configuration = new ConfigurationManager();
        configuration.AddEnvironmentVariables("COMPLIANCE_UNUSED_TEST_PREFIX_");

        // Act
        var act = () => configuration.AddComplianceEnvironmentAliases(new Dictionary<string, string?> { [name] = value });

        // Assert
        Assert.Throws<InvalidOperationException>(act);
    }
}
