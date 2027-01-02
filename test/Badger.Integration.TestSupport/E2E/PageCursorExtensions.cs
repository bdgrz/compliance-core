using System.Text.Json;

namespace Badger.Tests.E2E;

static class PageCursorExtensions
{
    /// <summary>Reads Portia's page cursor, which the last page leaves out.</summary>
    public static string? NextCursor(this JsonElement page) =>
        page.TryGetProperty("nextCursor", out var cursor) ? cursor.GetString() : null;
}
