using Cntryl.Portia;
using Badger.Features.AccessControl.Events;
using Badger.Features.Programs.Models;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Programs.Contracts;

/// <summary>A request authorized through the program that owns an existing resource.</summary>
public interface IProgramResourceRequest : IProgramManagementRequest
{
    Uuid ResourceId { get; }
    ProgramResourceKind ResourceKind { get; }

    string RequiredPermission => IProgramScopedRequest.ManagementPermission;
}

/// <summary>A read request authorized through the program that owns an existing resource.</summary>
public interface IProgramReadResourceRequest : IProgramResourceRequest
{
    string IProgramResourceRequest.RequiredPermission => IProgramReadRequest.ReadPermission;
}
