using Badger.Execution.Persistence;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Content.Persistence;
using Badger.Features.NamedRecords.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.UserIdentities.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Evaluations.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Operations.Readers;
namespace Badger.Tests.Testing;

/// <summary>An operating reader over an empty immutable content store, for tests that never read operating state.</summary>
static class EmptyOperations
{
    public static ControlOperationsReader Reader(IAggregateReader reader, IDomainEventReader events) => new(reader,
        events, new FitzKvImmutableContentStore(new PersistenceKvClient(new InMemoryKvClient())));

    /// <summary>An evaluation reader over an empty immutable content store, for tests that never read evaluations.</summary>
    public static ControlEvaluationReader Evaluations(IAggregateReader reader, IDomainEventReader events) => new(
        reader, events, new FitzKvImmutableContentStore(new PersistenceKvClient(new InMemoryKvClient())));
}
