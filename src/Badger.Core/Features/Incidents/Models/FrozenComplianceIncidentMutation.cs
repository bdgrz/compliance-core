using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Evidence.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Incidents.Models;

/// <summary>Verified preparation data consumed synchronously by the native owner at its exact cut.</summary>
public sealed record FrozenComplianceIncidentMutation(ComplianceIncidentView? Before, ComplianceIncidentView After,
    ComplianceIncidentCurrentAuthority? BeforeAuthority, ComplianceIncidentCurrentAuthority Authority,
    ImmutableContentRef CurrentContent, ImmutableContentRef Change, ComplianceIncidentMutation Mutation, object Payload,
    ComplianceIncidentAuthorityHeader Header);
