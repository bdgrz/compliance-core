using System.Globalization;
using System.Text.Json;
using Badger.Features.Commitments.Aggregates;
using Badger.Tests.Testing;
using Cntryl.Portia;

namespace Badger.Tests.E2E;

/// <summary>Supplies explicit authored identities to the commitment HTTP contracts.</summary>
static class CommitmentHttpRequests
{
    public static Task<HttpResponseMessage> CreateAsync(HttpClient client, string tenantId, string programId, object body)
    {
        var request = JsonSerializer.SerializeToNode(body)!.AsObject();
        var draftId = CommitmentDraft.IdFor(Uuid.Parse(tenantId, CultureInfo.InvariantCulture),
            Uuid.Parse(programId, CultureInfo.InvariantCulture), request["kind"]!.GetValue<string>(),
            request["identifier"]!.GetValue<string>());
        request["program_id"] = programId;
        return client.ForTenant(tenantId).PutAsJsonAsync($"/v1/commitment-drafts/{draftId}", request);
    }

    public static Task<HttpResponseMessage> ReviseAsync(HttpClient client, string tenantId, string programId,
        string draftId, object body) =>
        SendAsync(client, tenantId, programId, $"/v1/commitment-drafts/{draftId}/draft-revisions", body);

    public static Task<HttpResponseMessage> DecideAsync(HttpClient client, string tenantId, string programId,
        string draftId, string decisions, object body) =>
        SendAsync(client, tenantId, programId, $"/v1/commitment-drafts/{draftId}/{decisions}", body);

    static Task<HttpResponseMessage> SendAsync(HttpClient client, string tenantId, string programId, string collection,
        object body)
    {
        var request = JsonSerializer.SerializeToNode(body)!.AsObject();
        request["program_id"] = programId;
        var commandId = request["command_id"]?.GetValue<string>() ?? Uuid.CreateVersion4().ToString();
        request.Remove("command_id");
        return client.ForTenant(tenantId).PutAsJsonAsync($"{collection}/{commandId}", request);
    }
}
