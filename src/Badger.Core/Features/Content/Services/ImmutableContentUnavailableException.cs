using Badger.Features.Programs.Readers;
using Badger.Features.UserIdentities.Processes;
namespace Badger.Features.Content.Services;

/// <summary>Stored content has not become readable yet; durable receivers keep the operation pending.</summary>
public sealed class ImmutableContentUnavailableException(string message) : ImmutableContentIntegrityException(message);
