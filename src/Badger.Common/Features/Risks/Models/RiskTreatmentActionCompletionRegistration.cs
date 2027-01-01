using Cntryl.Portia;
namespace Badger.Features.Risks.Models;

public sealed record RiskTreatmentActionCompletionRegistration(Uuid SubmissionId, long Revision);
