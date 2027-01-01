using Cntryl.Portia;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Incidents.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.E2E;

/// <summary>
///     Builds a <see cref="WebApplicationFactory{TEntryPoint}" /> that connects for real to the
///     e2e broker stack -- unlike <c>ComplianceWebTests.CreateBrokerFreeFactory</c>, nothing here
///     is stripped, so writes really go through Fitz KV and real JSON serialization, and scans
///     really go over the wire. That's the point: this is what makes the suite able to catch bugs
///     <c>Cntryl.Fitz.Testing.InMemoryKvClient</c>-backed unit tests structurally cannot.
/// </summary>
static class E2EAppFactory
{
    public static WebApplicationFactory<Program> Create(BrokerStackFixture broker,
        string? applicationName = null) => Create(broker.WebSocketEndpoint, applicationName);

    public static WebApplicationFactory<Program> Create(string webSocketEndpoint,
        string? applicationName = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("BDGRZ_DEVELOPER_AUTH", "true");
            builder.UseSetting("Fitz:Endpoint", webSocketEndpoint);
            builder.UseSetting("Fitz:ApplicationName", applicationName ?? $"compliance-e2e-{Guid.NewGuid():N}");
            builder.UseSetting("Fitz:StartupTimeoutSeconds", "30");
            if (TestHostMode.Current == "in-process")
                builder.ConfigureServices(services => services.AddPortia().AddWorkers());
        });
}
