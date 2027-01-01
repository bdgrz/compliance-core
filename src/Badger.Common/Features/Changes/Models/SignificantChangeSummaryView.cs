using Cntryl.Portia;
namespace Badger.Features.Changes.Models;

/// <summary>Changes within the authorized program/period scope.</summary>
public sealed record SignificantChangeSummaryView(Uuid TenantId, Uuid ProgramId, Uuid SignificantChangeId, string Name, string Status, DateTimeOffset UpdatedAt);
