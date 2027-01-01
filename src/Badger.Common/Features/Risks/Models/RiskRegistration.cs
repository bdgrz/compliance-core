using Cntryl.Portia;
namespace Badger.Features.Risks.Models;

public sealed record RiskRegistration(Uuid RiskId, string Identifier, long Revision);
