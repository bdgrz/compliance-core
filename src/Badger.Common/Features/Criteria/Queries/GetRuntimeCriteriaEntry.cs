using Badger.Features.AccessControl.Contracts;
using Badger.Features.Criteria.Models;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Queries;

/// <summary>Reads one entry with its published-cut and resolution status.</summary>
[Discriminator("bdgrz.criteria.runtime.entry.get", 1)]
public sealed record GetRuntimeCriteriaEntry(Uuid TenantId, Uuid EditionId, string Identifier)
    : IReadOnlyRequest, IRequest<RuntimeCriteriaEntry>, ITenantAccessRequest, ICallable;
