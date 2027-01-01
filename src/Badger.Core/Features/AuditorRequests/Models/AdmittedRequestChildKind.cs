using System.Text.Json.Serialization;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.AuditorRequests.Models;

/// <summary>The kind of child a request resolution drains or holds: a response, a comment or a sample selection.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<AdmittedRequestChildKind>))]
public enum AdmittedRequestChildKind
{
    /// <summary>An auditor response, held by the resolution.</summary>
    [JsonStringEnumMemberName("auditor_response")]
    Response,

    /// <summary>An auditor comment thread, drained by the resolution.</summary>
    [JsonStringEnumMemberName("auditor_comment")]
    Comment,

    /// <summary>A sample selection, drained by the resolution.</summary>
    [JsonStringEnumMemberName("auditor_sample_selection")]
    SampleSelection,
}
