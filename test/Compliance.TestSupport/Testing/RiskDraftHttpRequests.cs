using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Cntryl.Portia;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.AuditPopulations.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Processes;
using Bdgrz.Compliance.Features.ControlMappings.History;
using Bdgrz.Compliance.Features.Controls.Contracts;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.Incidents.Rules;
using Bdgrz.Compliance.Features.NativeOperations.History;
using Bdgrz.Compliance.Features.Operations.History;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Programs.Readers;
using Bdgrz.Compliance.Features.Readiness.Rules;
using Bdgrz.Compliance.Features.Remediation.Processes;
using Bdgrz.Compliance.Features.Retention.Models;
using Bdgrz.Compliance.Features.SourceFacts.Models;
using Bdgrz.Compliance.Features.SystemDescription.Projections;
using Bdgrz.Compliance.Features.Tenants.Models;
using Bdgrz.Compliance.Tests.Features.AccessControl.Tests;
using Bdgrz.Compliance.Features.Exports.Commands;
using Bdgrz.Compliance.Features.Risks.Aggregates;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
namespace Bdgrz.Compliance.Tests.Testing;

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
