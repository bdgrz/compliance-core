using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Risks.Commands;
namespace Badger.Features.Risks.Models;

/// <summary>The exact authored publication and immutable version it produced.</summary>
public sealed record RiskMethodPublicationContent(PublishRiskMethodVersion Request, RiskMethodVersionView Version);
