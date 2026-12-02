using System.Text.Json;
using System.Text.Json.Serialization;
using Bdgrz.Compliance.Features.Authentication;
using Bdgrz.Compliance.Features.Evidence.Models;
using Microsoft.AspNetCore.Mvc;

namespace Bdgrz.Compliance;

[JsonSourceGenerationOptions(
    JsonSerializerDefaults.Web,
    PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(ComplianceAuthenticationClientConfiguration))]
[JsonSerializable(typeof(BrowserSession))]
[JsonSerializable(typeof(ProblemDetails))]
[JsonSerializable(typeof(EvidenceArtifactContent))]
[JsonSerializable(typeof(EvidenceCapture))]
sealed partial class ComplianceJsonContext : JsonSerializerContext;
