using Cntryl.Portia;
namespace Badger.Features.Readiness.Models;

public sealed record ReadinessAssessmentRegistration(Uuid AssessmentId, long Revision);
