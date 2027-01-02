using Cntryl.Portia;
namespace Badger.Features.Processes.Processes;

/// <summary>
///     Raised by a receiver factory when a command it depends on was refused. The driver keeps the refusal's own
///     transience: a transient refusal is retried, a permanent one quarantines the process for an operator.
/// </summary>
public sealed class ProcessStepRefusedException(RequestError error) : Exception(error.Message)
{
    /// <summary>The refusal as the dependency returned it.</summary>
    public RequestError Error { get; } = error;
}
