using Badger.Features.AccessControl.Models;
namespace Badger.Features.Risks.Models;

public sealed record RiskTreatmentView(string Kind, string Rationale, ActorReference ChosenBy,
    DateTimeOffset ChosenAt);
