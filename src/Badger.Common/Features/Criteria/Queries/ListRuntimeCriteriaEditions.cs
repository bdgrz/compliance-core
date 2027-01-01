using Badger.Features.AccessControl.Contracts;
using Badger.Features.Criteria.Models;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Queries;

/// <summary>Reads a bounded page of published criteria editions.</summary>
[Discriminator("bdgrz.criteria.runtime.editions.list", 1)]
public sealed record ListRuntimeCriteriaEditions(Uuid TenantId, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<RuntimeCriteriaEditionsPage>, ITenantAccessRequest, ICallable;
