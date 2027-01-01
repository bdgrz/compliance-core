using Cntryl.Portia;
using Badger.Features.Retention.Models;
namespace Badger.Features.MethodologyTemplates.Models;

/// <summary>Tenant-owned adopt, adapt, or decline decision for an exact successor.</summary>
public sealed record TemplateApplicationSuccessorDecisionView(
    Uuid TemplateVersionId,
    long TemplateVersionNumber,
    string Disposition,
    string Rationale,
    Uuid DecidedByMemberId,
    string DecidedByDisplay,
    DateTimeOffset DecidedAt);
