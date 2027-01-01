using Badger.Features.Criteria.Models;
using Badger.Features.Tenants.Contracts;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Queries;

/// <summary>Reads one edition's draft, publication and label-transition state.</summary>
[Discriminator("bdgrz.criteria.edition.draft.get", 1)]
public sealed record GetCriteriaEditionDraft(Uuid EditionId)
    : IReadOnlyRequest, IRequest<CriteriaEditionDraftView>, IPlatformOperatorRequest, ICallable;
