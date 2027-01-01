using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Commitments.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Testing;

/// <summary>Supplies explicit authored identities to the selected Commitment HTTP contracts used by broker acceptance cases.</summary>
static class CommitmentHttpRequests
{
    public static Task<HttpResponseMessage> CreateAsync(HttpClient client, string collection, object body)
    {
        var parts = collection.Split('/');
        var tenant = Uuid.Parse(parts[4], CultureInfo.InvariantCulture);
        var program = Uuid.Parse(parts[6], CultureInfo.InvariantCulture);
        var request = JsonSerializer.SerializeToNode(body)!.AsObject();
        var draft = CommitmentDraft.IdFor(tenant, program, request["kind"]!.GetValue<string>(), request["identifier"]!.GetValue<string>());
        request["draft_id"] = draft.ToString();
        return client.PutAsJsonAsync($"{collection}/{draft}", request);
    }

    public static Task<HttpResponseMessage> ReviseAsync(HttpClient client, string draft, object body)
    {
        var request = WithCommand(body, out var command);
        return client.PutAsJsonAsync($"{draft}/draft-revisions/{command}", request);
    }

    public static Task<HttpResponseMessage> DecideAsync(HttpClient client, string decisionCollection, object body)
    {
        var request = WithCommand(body, out var command);
        return client.PutAsJsonAsync($"{decisionCollection}/{command}", request);
    }

    static JsonObject WithCommand(object body, out Uuid command)
    {
        var request = JsonSerializer.SerializeToNode(body)!.AsObject();
        command = request["command_id"] is { } retained
            ? Uuid.Parse(retained.GetValue<string>(), CultureInfo.InvariantCulture) : Uuid.CreateVersion4();
        request["command_id"] = command.ToString();
        return request;
    }
}
