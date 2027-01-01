using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.MethodologyTemplates.Models;

/// <summary>Immutable lookup of an exact published version identity, never a current-state authorization source.</summary>
public sealed record MethodologyTemplatePublishedIdentity(Uuid VersionId, Uuid TemplateId, long VersionNumber,
    DateTimeOffset PublishedAt, bool SeparateDraftLine = false);
