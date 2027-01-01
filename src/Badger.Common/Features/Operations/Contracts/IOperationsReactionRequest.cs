using Cntryl.Portia;
namespace Badger.Features.Operations.Contracts;

/// <summary>A request only Portia's trusted system actor may dispatch from an operations reactor.</summary>
public interface IOperationsReactionRequest : IRequestBase;
