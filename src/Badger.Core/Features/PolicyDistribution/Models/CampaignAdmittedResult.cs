using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.PolicyDistribution.Models;

/// <summary>One participant result a campaign admitted: its root operation, person, kind and admission fact.</summary>
public sealed record CampaignAdmittedResult(Uuid OperationId, Uuid PersonId, CampaignParticipantResultKind Kind,
    NativeFactReference Admission);
