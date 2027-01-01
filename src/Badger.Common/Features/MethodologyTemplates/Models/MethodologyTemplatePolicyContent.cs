using Badger.Features.Policies.Models;

namespace Badger.Features.MethodologyTemplates.Models;

/// <summary>Complete firm-authored policy input, including its actual audience and review cadence.</summary>
public sealed record MethodologyTemplatePolicyContent(string Identifier, PolicyContent Content);
