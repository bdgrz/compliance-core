using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
namespace Badger.Features.AuditPackages.Contracts;

/// <summary>Marks typed internal effects whose handlers independently verify the exact committed source.</summary>
public interface IAuditPackageReceiver : IRequestBase;
