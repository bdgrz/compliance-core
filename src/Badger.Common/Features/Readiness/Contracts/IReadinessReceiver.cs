using Cntryl.Portia;
using Badger.Features.Retention.Models;
namespace Badger.Features.Readiness.Contracts;

/// <summary>Marks the trusted internal receiver commands of the readiness run and readiness decision processes.</summary>
public interface IReadinessReceiver : IRequestBase;
