using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AuditPackages.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Independence.Contracts;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Exports.Commands;
namespace Badger.Features.Independence.Services;

/// <summary>
///     Creates the waiver proof resolver on first use. Its stream-backed source fact resolver cannot be constructed by
///     the production container until the shared connection publishes its stream client, so a command that never needs
///     a waiver proof must not construct it.
/// </summary>
public sealed class DeferredSeparationOfDutiesWaiverProofResolver(Func<ISeparationOfDutiesWaiverProofResolver> create)
    : ISeparationOfDutiesWaiverProofResolver
{
    ISeparationOfDutiesWaiverProofResolver? _resolver;

    /// <inheritdoc />
    public ValueTask<Result<SeparationOfDutiesWaiverProof>> ResolveAsync(SeparationOfDutiesWaiverProofScope scope,
        DateTimeOffset at, CancellationToken ct = default) => Resolver.ResolveAsync(scope, at, ct);

    /// <inheritdoc />
    public ValueTask<Result> VerifyAsync(SeparationOfDutiesWaiverProof proof, DateTimeOffset at,
        CancellationToken ct = default) => Resolver.VerifyAsync(proof, at, ct);

    ISeparationOfDutiesWaiverProofResolver Resolver => _resolver ??= create();
}
