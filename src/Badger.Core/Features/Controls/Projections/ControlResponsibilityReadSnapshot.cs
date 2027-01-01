using Cntryl.Portia;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Responsibilities.Models;
namespace Badger.Features.Controls.Projections;

/// <summary>Read-only source reconstruction for one exact responsibility scope.</summary>
public sealed class ControlResponsibilityReadSnapshot(Uuid tenantId, ResponsibilityScope scope,
    IReadOnlyList<ResponsibilityAssignmentView> assignments)
{
    public Uuid TenantId => tenantId;
    public ResponsibilityScope Scope => scope;
    public IReadOnlyList<ResponsibilityAssignmentView> ReadAssignments() => assignments;
}
