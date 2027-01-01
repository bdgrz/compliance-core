using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Processes.Models;
namespace Badger.Tests.Features.Processes.Tests;

/// <summary>Test-only receiver command dispatched by the process driver.</summary>
[Discriminator("test.process.receive", 1)]
sealed record ProbeReceive(Uuid CommandId, string Receiver, string? Target) : IRequest<ReceiverOutcome>,
    IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
