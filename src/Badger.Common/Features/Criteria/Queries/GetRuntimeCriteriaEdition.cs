using Badger.Features.AccessControl.Contracts;
using Badger.Features.Criteria.Models;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Queries;

/// <summary>Reads one runtime edition and its source-coverage status.</summary>
[Discriminator("bdgrz.criteria.runtime.edition.get", 1)]
public sealed record GetRuntimeCriteriaEdition(Uuid TenantId, Uuid EditionId)
    : IReadOnlyRequest, IRequest<RuntimeCriteriaEdition>, ITenantAccessRequest, ICallable;
