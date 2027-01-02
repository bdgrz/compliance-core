using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Workforce.Aggregates;
namespace Badger.Features.PolicyDistribution.Projections;

/// <summary>One immutable capture of a person's authoritative member links for this evaluation.</summary>
public sealed record PolicyAcknowledgementPersonSnapshot(Uuid TenantId, Uuid PersonId, bool IsCreated,
    long Revision, ulong CommittedStreamPosition, IReadOnlyList<Uuid> LinkedUserIds)
{
    /// <summary>Whether any platform member is this person, so nobody else may acknowledge for them.</summary>
    public bool HasLinkedMember => LinkedUserIds.Count > 0;

    public bool IsLinkedTo(Uuid userId) => userId != Uuid.Empty && LinkedUserIds.Contains(userId);

    public static PolicyAcknowledgementPersonSnapshot Capture(Person person)
    {
        ArgumentNullException.ThrowIfNull(person);
        return new(Uuid.Parse(person.Stream.Realm, null), person.Id, person.IsCreated, person.Revision,
            person.CommittedStreamPosition, person.LinkedUserIds);
    }
}
