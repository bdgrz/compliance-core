using Cntryl.Portia;

namespace Bdgrz.Compliance.Tests.Testing;

/// <summary>Runs the real reactor runner against the checkpoint store inspected by the test.</summary>
sealed class CheckpointReactorTestRunner(IDomainEventReader events, IProjectionCheckpointStore checkpoints)
{
    public async Task RunAsync(Reactor reactor)
    {
        var identity = new CheckpointIdentity(reactor.Name, reactor.Pattern);
        var checkpoint = await checkpoints.LoadAsync(identity);
        var runner = new ReactorRunner(events);
        while (true)
        {
            var next = await runner.RunAsync(reactor, checkpoint);
            if (next == checkpoint)
                return;
            checkpoint = next;
        }
    }

    public Task RewindAsync(Reactor reactor) => checkpoints.SaveAsync(
        new CheckpointIdentity(reactor.Name, reactor.Pattern), ProjectionCheckpoint.Start).AsTask();
}
