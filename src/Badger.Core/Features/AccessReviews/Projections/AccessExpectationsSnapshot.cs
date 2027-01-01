using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Models;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.AccessReviews.Projections;

/// <summary>
///     A system instance's expectations, expectation exceptions and missing-population exceptions composed from their
///     independent owners at read time. System-level coverage is a read model; nothing here is an atomic owner.
/// </summary>
public sealed class AccessExpectationsSnapshot(Uuid tenantId, Uuid systemInstanceId,
    IReadOnlyList<AccessExpectationView> expectations, IReadOnlyList<AccessExpectationExceptionView> exceptions,
    IReadOnlyList<AccessPopulationExceptionView> populationExceptions)
{
    /// <summary>Every expectation of every line.</summary>
    public IReadOnlyList<AccessExpectationView> Expectations => expectations;

    /// <summary>Every expectation exception.</summary>
    public IReadOnlyList<AccessExpectationExceptionView> Exceptions => exceptions;

    /// <summary>Every missing-population exception.</summary>
    public IReadOnlyList<AccessPopulationExceptionView> PopulationExceptions => populationExceptions;

    /// <summary>The composed view.</summary>
    public AccessExpectationsView ToView() => new(tenantId, systemInstanceId, [.. expectations], [.. exceptions],
        [.. populationExceptions]);

    /// <summary>
    ///     Approved expectations effective at <paramref name="at" />. An approved successor ends its
    ///     predecessor from the successor's effective date.
    /// </summary>
    public IReadOnlyList<AccessExpectationView> EffectiveAt(DateTimeOffset at) =>
        expectations.Where(expectation => expectation.Status == AccessExpectation.Approved &&
                                          expectation.EffectiveFrom <= at &&
                                          (expectation.EffectiveUntil is null || at < expectation.EffectiveUntil) &&
                                          !expectations.Any(successor =>
                                              successor.Status == AccessExpectation.Approved &&
                                              successor.SupersedesExpectationId == expectation.ExpectationId &&
                                              successor.EffectiveFrom <= at))
            .ToArray();

    /// <summary>The latest missing-population exception that is approved and unexpired at <paramref name="at" />.</summary>
    public AccessPopulationExceptionView? PopulationExceptionAt(DateTimeOffset at) =>
        populationExceptions.LastOrDefault(exception => exception.ApprovedAt <= at && at < exception.ExpiresAt);
}
