namespace Bdgrz.Compliance.Tests.Testing;

static class RiskMethodTestData
{
    public static IReadOnlyList<string> Scale(int count = 5) =>
        [.. Enumerable.Range(1, count).Select(level => $"Level {level}")];
}
