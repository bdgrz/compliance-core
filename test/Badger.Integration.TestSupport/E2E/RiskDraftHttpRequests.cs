using System.Globalization;
using System.Text.Json;
using Badger.Features.Risks.Aggregates;
using Badger.Tests.Testing;
using Cntryl.Portia;

namespace Badger.Tests.E2E;

/// <summary>Supplies explicit authored identities to the risk draft HTTP contracts.</summary>
static class RiskDraftHttpRequests
{
    public static Task<HttpResponseMessage> CreateAsync(HttpClient client, string tenantId, string programId, object body)
    {
        var request = JsonSerializer.SerializeToNode(body)!.AsObject();
        var riskId = RiskIdFor(tenantId, programId, request["identifier"]!.GetValue<string>());
        request["program_id"] = programId;
        return client.ForTenant(tenantId).PutAsJsonAsync($"/v1/risks/{riskId}", request);
    }

    public static Task<HttpResponseMessage> ReviseAsync(HttpClient client, string tenantId, string programId,
        string riskId, object body)
    {
        var request = JsonSerializer.SerializeToNode(body)!.AsObject();
        request["program_id"] = programId;
        request["command_id"] ??= Uuid.CreateVersion4().ToString();
        return client.ForTenant(tenantId).PutAsJsonAsync($"/v1/risks/{riskId}/draft", request);
    }

    public static Uuid RiskIdFor(string tenantId, string programId, string identifier) =>
        RiskDraft.IdFor(Uuid.Parse(tenantId, CultureInfo.InvariantCulture),
            Uuid.Parse(programId, CultureInfo.InvariantCulture), identifier);
}
