using System.Collections;
using System.Reflection;
using Badger.Execution.Persistence;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Persistence;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Features.AuditPackages.Aggregates;
using Badger.Features.AuditPackages.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.AuditPackages.Tests;

public sealed class AuditPackageManifestHistoryBoundaryTests
{
    [Fact]
    public async Task ShouldRetainBoundedManifestAuthorityGivenManyActualNativeManifestVersions()
    {
        // Arrange
        var events = new InMemoryEventStore();
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(events);
        services.AddSingleton<IDomainEventReader>(events);
        services.AddPortia();
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await using var scope = provider.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var writer = scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
        var content = new FitzKvImmutableContentStore(new PersistenceKvClient(new InMemoryKvClient()));
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var package = Uuid.CreateVersion4();
        var actor = Uuid.CreateVersion4();
        var at = DateTimeOffset.UtcNow;
        var rules = new AuditPackageRules(tenant, program, package);
        var selection = new[]
        {
            new AuditPackageSelectionEntry("control_matrix", "control-source", "control", Uuid.CreateVersion4(),
                1, "csv", new string('b', 64), 512, "product_calculated"),
        };
        Assert.Null(rules.Create(new AuditPackageContent(Uuid.CreateVersion4(), "type_i", "type_i_baseline",
            Uuid.CreateVersion4(), new string('a', 64), "Exact package", selection), actor, "Author", at));
        Build(1);
        await PackageSeeds.WriteAsync(reader, writer, events, content, rules.Current!, TestContext.Current.CancellationToken);
        for (var version = 2; version <= 32; version++)
        {
            Assert.Null(rules.Amend(rules.Revision, $"Exact package {version}", Uuid.CreateVersion4(),
                new string('a', 64), selection, actor, "Author", at.AddMinutes(version * 3)));
            Build(version);
            await PackageSeeds.AppendAsync(reader, writer, events, content, rules.Current!, TestContext.Current.CancellationToken);
        }

        void Build(int version)
        {
            Assert.Null(rules.RequestBuild(rules.Revision, $"build-{version}", actor, "Author",
                at.AddMinutes(version * 3 + 1)));
            var current = rules.Current!.Versions[^1];
            var attempt = current.BuildAttempts[^1];
            Assert.Null(rules.RecordBuildResult(rules.Revision, attempt.BuildAttemptId,
                new AuditPackageBuildOutput(current.Manifest.AuditPackageManifestId, current.Manifest.ManifestSha256,
                    current.Manifest.Entries, Uuid.CreateVersion4(), new string('c', 64), 4096, null),
                null, "build-worker", at.AddMinutes(version * 3 + 2)));
        }

        // Act
        var owner = await reader.HydrateAsync(new AuditPackageManifest(tenant, package), TestContext.Current.CancellationToken);
        var retained = typeof(AuditPackageManifest).GetFields(BindingFlags.Instance | BindingFlags.NonPublic |
                BindingFlags.DeclaredOnly).Select(field => field.GetValue(owner)).OfType<IEnumerable>()
            .Where(value => value is not string).Sum(value => value.Cast<object>().Count());

        // Assert
        Assert.Equal(32, owner.CurrentVersion);
        Assert.Equal(96, owner.Revision);
        Assert.True(retained <= 8, $"The command owner retained {retained} historical collection entries.");
    }
}
