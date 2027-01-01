using System.Globalization;
using System.Text.Json;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.Workforce.Commands;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce;

/// <summary>Reads tenant selection from the header and person/operation identities from the route.</summary>
static class PersonHttp
{
    public sealed record RecordBody(string DisplayName, string? WorkEmail = null, PersonalContactDetails? PersonalContact = null);
    public sealed record ChangeDetailsBody(long ExpectedRevision, string DisplayName, string? WorkEmail = null, PersonalContactDetails? PersonalContact = null);
    public sealed record CorrelateBody(long ExpectedRevision, Uuid? UserId = null);
    public static async ValueTask<RecordPerson> BindRecordAsync(HttpContext context, CancellationToken ct)
    {
        using var document = await PortiaHttpBinding.ReadJsonBodyAsync(context, true, ct).ConfigureAwait(false);
        var body = document.RootElement;
        var tenant = Identity(context, body, "tenant_id");
        var person = Identity(context, body, "person_id");
        var options = PortiaHttpBinding.GetJsonOptions(context);
        return new RecordPerson(person, tenant,
            PortiaHttpBinding.ReadBody<RecordPerson, string>(body, options, 2, "DisplayName", "display_name", false, false, default!),
            PortiaHttpBinding.ReadBody<RecordPerson, string?>(body, options, 3, "WorkEmail", "work_email", true, true, default),
            PortiaHttpBinding.ReadBody<RecordPerson, PersonalContactDetails?>(body, options, 4, "PersonalContact", "personal_contact", true, true, default));
    }
    public static async ValueTask<ChangePersonDetails> BindChangeDetailsAsync(HttpContext context, CancellationToken ct)
    {
        using var document = await PortiaHttpBinding.ReadJsonBodyAsync(context, true, ct).ConfigureAwait(false);
        var body = document.RootElement;
        var tenant = Identity(context, body, "tenant_id");
        var person = Identity(context, body, "person_id");
        var command = Identity(context, body, "command_id");
        var options = PortiaHttpBinding.GetJsonOptions(context);
        return new ChangePersonDetails(command, tenant, person,
            PortiaHttpBinding.ReadBody<ChangePersonDetails, long>(body, options, 3, "ExpectedRevision", "expected_revision", false, false, default),
            PortiaHttpBinding.ReadBody<ChangePersonDetails, string>(body, options, 4, "DisplayName", "display_name", false, false, default!),
            PortiaHttpBinding.ReadBody<ChangePersonDetails, string?>(body, options, 5, "WorkEmail", "work_email", true, true, default),
            PortiaHttpBinding.ReadBody<ChangePersonDetails, PersonalContactDetails?>(body, options, 6, "PersonalContact", "personal_contact", true, true, default));
    }
    public static async ValueTask<CorrelatePersonMembership> BindCorrelateAsync(HttpContext context, CancellationToken ct)
    {
        using var document = await PortiaHttpBinding.ReadJsonBodyAsync(context, true, ct).ConfigureAwait(false);
        var body = document.RootElement;
        var tenant = Identity(context, body, "tenant_id");
        var person = Identity(context, body, "person_id");
        var command = Identity(context, body, "command_id");
        var options = PortiaHttpBinding.GetJsonOptions(context);
        return new CorrelatePersonMembership(command, tenant, person,
            PortiaHttpBinding.ReadBody<CorrelatePersonMembership, long>(body, options, 3, "ExpectedRevision", "expected_revision", false, false, default),
            PortiaHttpBinding.ReadBody<CorrelatePersonMembership, Uuid?>(body, options, 4, "UserId", "user_id", true, true, default));
    }
    static Uuid Identity(HttpContext context, JsonElement body, string name)
    {
        var raw = name == "tenant_id"
            ? PortiaHttpBinding.ReadHeader(context, "Tenant-Id")
            : context.Request.RouteValues[name]?.ToString();
        if (!Uuid.TryParse(raw, CultureInfo.InvariantCulture, out var value) || value == Uuid.Empty)
            throw new BadHttpRequestException($"Invalid person request identity '{name}'.");
        if (body.TryGetProperty(name, out var supplied) && (supplied.ValueKind != JsonValueKind.String ||
            !Uuid.TryParse(supplied.GetString(), CultureInfo.InvariantCulture, out var parsed) || parsed != value))
            throw new BadHttpRequestException("A body identity conflicts with the selected person request scope.");
        return value;
    }
}
