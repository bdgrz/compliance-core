using Cntryl.Portia;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.TechnologyInventory.Events;
namespace Badger.Features.AccessReviews.Models;

/// <summary>Why a variance item has its category, with the expectation or exception that explains it.</summary>
public sealed record AccessVarianceFinding(string Kind, Uuid? ExpectationId, Uuid? ExceptionId,
    string Explanation);
