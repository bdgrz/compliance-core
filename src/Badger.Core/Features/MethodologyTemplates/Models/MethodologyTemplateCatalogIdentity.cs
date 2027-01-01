using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
namespace Badger.Features.MethodologyTemplates.Models;

/// <summary>Stable discovery identity only; current/publication content is resolved from its native owner.</summary>
public sealed record MethodologyTemplateCatalogIdentity(Uuid TemplateId, DateTimeOffset FirstPublishedAt, bool SeparateDraftLine = false);
