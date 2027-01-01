using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Contracts;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Applications.Commands;
using Badger.Features.Applications.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.Applications;
namespace Badger.Features.Applications;

/// <summary>
///     The MCP shape of <see cref="ReviseApplication" />. It forwards to the one canonical revision command, so
///     the command id is the same typed logical identity on the wrapper and on the forwarded request, and the
///     setter-based field presence below becomes the same canonical <see cref="ApplicationUpdateAuthoredIntent" />
///     an HTTP revision produces.
/// </summary>
[Discriminator("bdgrz.application.revise.mcp-input", 1)]
public sealed class ReviseApplicationMcpInput : IRequest, IApplicationInventoryWriteRequest, ICallable, IIdentifiedRequest
{
    string? _classification;
    Uuid? _systemOwnerPersonId;
    Uuid? _accessOwnerPersonId;

    public required Uuid CommandId { get; init; }
    public required Uuid TenantId { get; init; }
    public required Uuid ApplicationId { get; init; }
    public required long ExpectedRevision { get; init; }
    public required string Name { get; init; }
    public required string Purpose { get; init; }
    public required string? OwnerReference { get; init; }
    // Regular setters preserve omission; generated init-only construction also assigns absent members.
    public string? Classification
    {
        get => _classification;
        set { _classification = value; ClassificationIntent = new(true); }
    }
    public Uuid? SystemOwnerPersonId
    {
        get => _systemOwnerPersonId;
        set { _systemOwnerPersonId = value; SystemOwnerIntent = new(true); }
    }
    public Uuid? AccessOwnerPersonId
    {
        get => _accessOwnerPersonId;
        set { _accessOwnerPersonId = value; AccessOwnerIntent = new(true); }
    }
    public bool? IsRestricted { get; init; }
    public string? ApplicationKind { get; init; }
    public string? Criticality { get; init; }

    [JsonIgnore]
    public ApplicationRevisionField ClassificationIntent { get; private set; }
    [JsonIgnore]
    public ApplicationRevisionField SystemOwnerIntent { get; private set; }
    [JsonIgnore]
    public ApplicationRevisionField AccessOwnerIntent { get; private set; }

    Uuid IIdentifiedRequest.RequestId => CommandId;
}
