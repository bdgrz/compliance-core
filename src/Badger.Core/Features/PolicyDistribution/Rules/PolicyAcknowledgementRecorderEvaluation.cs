using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Projections;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Workforce.Aggregates;
namespace Badger.Features.PolicyDistribution.Rules;

/// <summary>A denial-only evaluation; ordinary membership, grants and campaign audience checks remain required.</summary>
public sealed record PolicyAcknowledgementRecorderEvaluation(PolicyAcknowledgementPersonSnapshot Person,
    bool IsSelf, bool CanRecordProxy);
