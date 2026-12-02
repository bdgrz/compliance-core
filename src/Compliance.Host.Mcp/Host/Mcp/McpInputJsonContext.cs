using System.Text.Json;
using System.Text.Json.Serialization;
using Bdgrz.Compliance.Features.Applications;
using Cntryl.Portia;

namespace Bdgrz.Compliance.Host.Mcp;

[PortiaJsonContext]
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(ReviseApplicationMcpInput))]
[JsonSerializable(typeof(PreviewApplicationChangeMcpInput))]
sealed partial class McpInputJsonContext : JsonSerializerContext;
