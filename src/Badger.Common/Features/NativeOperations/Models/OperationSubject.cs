using Cntryl.Portia;
using Badger.Features.Evidence.Models;
namespace Badger.Features.NativeOperations.Models;

/// <summary>Command subject and primary logical revision scope.</summary>
public sealed record OperationSubject(EventStreamAddress AffectedOwner, EventStreamAddress ExpectedRevisionOwner);
