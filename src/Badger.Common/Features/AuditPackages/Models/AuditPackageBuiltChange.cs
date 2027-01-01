using Cntryl.Portia;
namespace Badger.Features.AuditPackages.Models;

/// <summary>Only the successful verified output of one admitted build; attempts and failures are technical state.</summary>
public sealed record AuditPackageBuiltChange(Uuid BuildId, AuditPackageBuildOutput Output, DateTimeOffset CompletedAt);
