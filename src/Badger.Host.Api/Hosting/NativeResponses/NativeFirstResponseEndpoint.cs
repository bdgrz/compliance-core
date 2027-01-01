using Badger.Features.Boundaries.Rules;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Processes;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.UserIdentities.Processes;
namespace Badger.Hosting.NativeResponses;

/// <summary>Identifies the exact top-level request type whose generated endpoint has the native result adapter.</summary>
public sealed record NativeFirstResponseEndpoint(Type RequestType);
