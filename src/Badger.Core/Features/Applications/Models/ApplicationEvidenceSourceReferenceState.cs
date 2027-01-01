using Cntryl.Portia;
namespace Badger.Features.Applications.Models;

sealed record ApplicationEvidenceSourceReferenceCoverage(Uuid TenantId, Uuid ProgramId,
    long UnresolvedReferenceCount);
