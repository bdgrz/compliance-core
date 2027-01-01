using System.Text.Json;
using System.Text.Json.Serialization;
namespace Badger.Tests.Features.Kernel.Tests;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(DigestIntent))]
sealed partial class DigestIntentJsonContext : JsonSerializerContext;
