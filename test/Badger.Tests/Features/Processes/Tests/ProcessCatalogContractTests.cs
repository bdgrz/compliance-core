using Badger.Tests.Testing;
using Cntryl.Portia;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger;
using Badger.Features.Incidents.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Aggregates;
namespace Badger.Tests.Features.Processes.Tests;

public sealed class ProcessCatalogContractTests
{
    [Fact]
    public void ShouldMatchRuntimeContractGivenEveryRegisteredProcessDefinition()
    {
        // Arrange
        using var document = RuntimeProcessContracts.Read();
        var catalog = document.RootElement.GetProperty("processes").EnumerateArray()
            .ToDictionary(p => p.GetProperty("process").GetString()!, p => p);
        var services = new ServiceCollection();
        _ = services.AddCompliance(new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
                ["Fitz:ApplicationName"] = "compliance",
            }).Build());
        using var provider = services.BuildServiceProvider();

        // Act
        var registered = provider.GetRequiredService<ProcessCatalog>().Definitions;
        var handlers = services.Where(static descriptor => descriptor.ServiceType == typeof(RequestHandlerRegistration))
            .Select(static descriptor => ((RequestHandlerRegistration)descriptor.ImplementationInstance!).RequestType.Name)
            .ToHashSet(StringComparer.Ordinal);

        // Assert
        Assert.Equal(catalog.Keys.Order(StringComparer.Ordinal),
            registered.Select(definition => definition.Name).Order(StringComparer.Ordinal));
        foreach (var definition in registered)
        {
            var entry = Assert.Contains(definition.Name, catalog);
            Assert.Equal(entry.GetProperty("ordered").GetBoolean(), definition.Ordered);
            Assert.Equal(entry.GetProperty("rootSourceEvents").EnumerateArray().Select(e => e.GetString()),
                definition.RootSourceEvents);
            Assert.Equal(entry.GetProperty("stages").EnumerateArray().Select(s => s.GetProperty("stage").GetString()),
                definition.Stages.Select(s => s.Stage));
            Assert.Equal(entry.GetProperty("stages").EnumerateArray()
                    .SelectMany(s => s.GetProperty("receivers").EnumerateArray().Select(r => r.GetString())),
                definition.Stages.SelectMany(s => s.Receivers));
            Assert.Equal(entry.GetProperty("abort").EnumerateArray().Select(a => a.GetString()), definition.Abort);
            Assert.All(definition.Stages.SelectMany(static stage => stage.Receivers).Concat(definition.Abort),
                receiver => Assert.Contains(receiver, handlers));
        }
    }

    [Fact]
    public void ShouldRejectDuplicateRootGivenTwoDefinitions()
    {
        // Arrange
        var first = ProcessTestHost.Definition();
        var second = first with { Name = "Other" };

        // Act
        var failure = Record.Exception(() => new ProcessCatalog([first, second]));

        // Assert
        Assert.IsType<InvalidOperationException>(failure);
    }
}
