namespace Bdgrz.Compliance.Hosting;

/// <summary>Selects one of the operations sharing a path by a query parameter.</summary>
sealed record QuerySelectorMetadata(string Key, QuerySelectorKind Kind, string? ExpectedValue = null)
{
    public static QuerySelectorMetadata Missing(string key) => new(key, QuerySelectorKind.Missing);

    public static QuerySelectorMetadata Present(string key) => new(key, QuerySelectorKind.Present);

    public static QuerySelectorMetadata Literal(string key, string value) => new(key, QuerySelectorKind.Literal, value);

    public static QuerySelectorMetadata Invalid(string key) => new(key, QuerySelectorKind.Invalid);
}
