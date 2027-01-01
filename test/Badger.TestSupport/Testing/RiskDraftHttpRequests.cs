using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Exports.Commands;
using Badger.Features.Risks.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Testing;

/// <summary>Supplies explicit authored identities to the selected risk draft HTTP contracts in broker fixtures.</summary>
static class RiskDraftHttpRequests
{
    public static Uuid IdForCollection(string collection, string identifier)
    {
        var parts = collection.Split('/');
        return RiskDraft.IdFor(Uuid.Parse(parts[4], CultureInfo.InvariantCulture), Uuid.Parse(parts[6], CultureInfo.InvariantCulture), identifier);
    }
    public static Task<HttpResponseMessage> CreateAsync(HttpClient client, string collection, object body)
    {
        var request = JsonSerializer.SerializeToNode(body)!.AsObject();
        var risk = IdForCollection(collection, request["identifier"]!.GetValue<string>());
        request["risk_id"] = risk.ToString();
        return client.PutAsJsonAsync($"{collection}/{risk}", request);
    }
    public static Task<HttpResponseMessage> ReviseAsync(HttpClient client, string draft, object body)
    {
        var request = JsonSerializer.SerializeToNode(body)!.AsObject();
        request["command_id"] ??= Uuid.CreateVersion4().ToString();
        return client.PutAsJsonAsync(draft, request);
    }
}
