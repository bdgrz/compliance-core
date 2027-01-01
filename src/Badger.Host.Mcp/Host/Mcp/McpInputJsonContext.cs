using System.Text.Json;
using System.Text.Json.Serialization;
using Badger.Features.Applications;
using Cntryl.Portia;

namespace Badger.Host.Mcp;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(ReviseApplicationMcpInput))]
[JsonSerializable(typeof(PreviewApplicationChangeMcpInput))]
sealed partial class McpInputJsonContext : JsonSerializerContext;
