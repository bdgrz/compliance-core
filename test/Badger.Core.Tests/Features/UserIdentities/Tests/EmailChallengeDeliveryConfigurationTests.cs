using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Services;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.UserIdentities.Services;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger;
using Badger.Features.Incidents.Commands;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Authorizers;
using Badger.Features.Work.Commands;
namespace Badger.Tests.Features.UserIdentities.Tests;

public sealed class EmailChallengeDeliveryConfigurationTests
{
    [Fact]
    public void ShouldRejectMockDeliveryGivenProductionComposition()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = Configuration(null);

        // Act
        var failure = Assert.Throws<InvalidOperationException>(() =>
            services.AddCompliance(configuration, requireRealEmailDelivery: true));

        // Assert
        Assert.Contains("must be configured", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ShouldRejectMissingKeyGivenProductionSmtpConfiguration()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = Configuration(null, smtp: true);

        // Act
        var failure = Assert.Throws<InvalidOperationException>(() =>
            services.AddCompliance(configuration, requireRealEmailDelivery: true));

        // Assert
        Assert.Contains("active email delivery token key", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ShouldRegisterSmtpGivenProductionConfiguration()
    {
        // Arrange
        var services = new ServiceCollection();
        var key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var configuration = Configuration(key, smtp: true);

        // Act
        _ = services.AddCompliance(configuration, requireRealEmailDelivery: true);
        using var provider = services.BuildServiceProvider();

        // Assert
        Assert.IsType<SmtpEmailChallengeDelivery>(
            provider.GetRequiredService<IEmailChallengeDelivery>());
        Assert.IsType<SmtpTenantInvitationDelivery>(
            provider.GetRequiredService<ITenantInvitationDelivery>());
    }

    static IConfiguration Configuration(string? key, bool smtp = false)
    {
        var values = new Dictionary<string, string?>
        {
            ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
            ["Fitz:ApplicationName"] = "compliance",
            ["Cassie:ConnectionString"] = "Host=127.0.0.1;Port=1;Database=postgres;Username=root;Password=test",
            ["Compliance:EmailDelivery:Mode"] = smtp ? "smtp" : "mock",
            ["Compliance:EmailDelivery:Smtp:Host"] = "smtp.example.com",
            ["Compliance:EmailDelivery:Smtp:Port"] = "587",
            ["Compliance:EmailDelivery:Smtp:FromAddress"] = "verify@example.com",
            ["Compliance:EmailDelivery:ActiveTokenKeyId"] = key is null ? null : "current",
            ["Compliance:EmailDelivery:TokenKeys:current"] = key,
            ["Compliance:WorkDigest:ApplicationOrigin"] = "https://app.example",
            ["Compliance:WorkDigest:ClientWorkItemRouteTemplate"] =
                "/tenants/{tenant_id}/{tenant_slug}/programs/{program_id}/work/{work_item_id}",
        };
        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }
}
