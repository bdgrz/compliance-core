using System.Text.Json.Serialization;
using Badger.Features.AccessControl.Models;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Events;

[Discriminator("bdgrz.criteria.criteria-edition-draft-activated", 1)]
public sealed record CriteriaEditionDraftActivated(Uuid EditionId, Uuid DraftGeneration, Uuid OperationId,
    [property: JsonRequired] string Framework, string Label, long LabelGeneration, Uuid ReservationEventId) : DomainEvent;
