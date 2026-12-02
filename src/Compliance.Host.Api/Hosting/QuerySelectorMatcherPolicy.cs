using Microsoft.AspNetCore.Routing.Matching;

namespace Bdgrz.Compliance.Hosting;

/// <summary>Selects an endpoint before its authorization metadata is evaluated.</summary>
sealed class QuerySelectorMatcherPolicy : MatcherPolicy, IEndpointSelectorPolicy
{
    // Run after the HTTP method matcher has removed endpoints for other methods.
    public override int Order => 1000;

    public bool AppliesToEndpoints(IReadOnlyList<Endpoint> endpoints) =>
        endpoints.Any(endpoint => endpoint.Metadata.GetMetadata<QuerySelectorMetadata>() is not null);

    public Task ApplyAsync(HttpContext httpContext, CandidateSet candidates)
    {
        var matches = new bool[candidates.Count];
        for (var i = 0; i < candidates.Count; i++)
        {
            if (!candidates.IsValidCandidate(i))
                continue;

            var selector = candidates[i].Endpoint.Metadata.GetMetadata<QuerySelectorMetadata>();
            if (selector is null)
                continue;

            var exists = httpContext.Request.Query.TryGetValue(selector.Key, out var values);
            matches[i] = selector.Kind switch
            {
                QuerySelectorKind.Missing => !exists,
                QuerySelectorKind.Present => exists && values.Count == 1,
                QuerySelectorKind.Literal => exists && values.Count == 1 &&
                                             string.Equals(values[0], selector.ExpectedValue, StringComparison.Ordinal),
                QuerySelectorKind.Invalid => exists && (values.Count != 1 ||
                    !HasMatchingSelector(candidates, i, selector.Key, values[0])),
                _ => false,
            };
        }

        for (var i = 0; i < candidates.Count; i++)
        {
            if (candidates.IsValidCandidate(i) &&
                candidates[i].Endpoint.Metadata.GetMetadata<QuerySelectorMetadata>() is not null && !matches[i])
                candidates.SetValidity(i, false);
        }

        return Task.CompletedTask;
    }

    static bool HasMatchingSelector(CandidateSet candidates, int invalidIndex, string key, string? value)
    {
        for (var i = 0; i < candidates.Count; i++)
        {
            if (!candidates.IsValidCandidate(i) || candidates[i].Score != candidates[invalidIndex].Score)
                continue;

            var selector = candidates[i].Endpoint.Metadata.GetMetadata<QuerySelectorMetadata>();
            if (selector is null || !string.Equals(selector.Key, key, StringComparison.OrdinalIgnoreCase))
                continue;

            if (selector.Kind == QuerySelectorKind.Present ||
                selector.Kind == QuerySelectorKind.Literal &&
                string.Equals(value, selector.ExpectedValue, StringComparison.Ordinal))
                return true;
        }

        return false;
    }
}
