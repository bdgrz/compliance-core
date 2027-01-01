using Cntryl.Portia;

namespace Badger.Features.Criteria.Models;

/// <summary>One independently recorded support or coverage disclosure.</summary>
public sealed record RuntimeCriteriaDisclosure(Uuid EditionId, string Category, string Code, string Note);
