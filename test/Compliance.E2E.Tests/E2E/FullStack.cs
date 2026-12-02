using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;

namespace Bdgrz.Compliance.Tests.E2E;

/// <summary>Owns an isolated deployment of the three hosts and their backing services.</summary>
sealed class FullStack : IAsyncDisposable
{
    readonly string _project = $"compliance-e2e-{Guid.NewGuid():N}";
    readonly string _composeFile = Path.Combine(AppContext.BaseDirectory, "E2E", "full-stack.compose.yml");
    readonly Dictionary<string, string> _environment = new(StringComparer.Ordinal)
    {
        ["COMPLIANCE_E2E_API_IMAGE"] = RequiredImage("COMPLIANCE_E2E_API_IMAGE"),
        ["COMPLIANCE_E2E_MCP_IMAGE"] = RequiredImage("COMPLIANCE_E2E_MCP_IMAGE"),
        ["COMPLIANCE_E2E_WORKER_IMAGE"] = RequiredImage("COMPLIANCE_E2E_WORKER_IMAGE"),
        ["E2E_SESSION_KEY"] = NewSecret(),
        ["E2E_EMAIL_TOKEN_KEY"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        ["E2E_CASSIE_PASSWORD"] = NewSecret(),
        ["E2E_STORAGE_ACCESS_KEY"] = NewSecret(),
        ["E2E_STORAGE_SECRET_KEY"] = NewSecret(),
    };
    bool _started;

    public Uri ApiAddress { get; private set; } = null!;
    public Uri McpAddress { get; private set; } = null!;
    public string EmailTokenKey => _environment["E2E_EMAIL_TOKEN_KEY"];

    public async Task StartAsync(CancellationToken ct)
    {
        // Host images must already exist locally: the E2E job builds the exact revision once.
        foreach (var key in new[] { "COMPLIANCE_E2E_API_IMAGE", "COMPLIANCE_E2E_MCP_IMAGE", "COMPLIANCE_E2E_WORKER_IMAGE" })
            await RunAsync(ct, "image", "inspect", _environment[key]).ConfigureAwait(false);

        // Compose can create resources before returning an error.
        _started = true;
        try
        {
            await ComposeAsync(ct, "up", "--detach", "--no-build").ConfigureAwait(false);
            ApiAddress = await AddressAsync("api", ct).ConfigureAwait(false);
            McpAddress = await AddressAsync("mcp", ct).ConfigureAwait(false);
            await Task.WhenAll(WaitReadyAsync(ApiAddress, ct), WaitReadyAsync(McpAddress, ct))
                .ConfigureAwait(false);
        }
        catch (Exception startupError)
        {
            try
            {
                await DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception cleanupError)
            {
                throw new AggregateException("The full-stack fixture failed to start and clean up.",
                    startupError, cleanupError);
            }
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (!_started)
            return;

        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        await ComposeAsync(timeout.Token, "down", "--volumes", "--remove-orphans").ConfigureAwait(false);
        _started = false;
    }

    async Task<Uri> AddressAsync(string service, CancellationToken ct)
    {
        var output = (await ComposeAsync(ct, "port", service, "8080").ConfigureAwait(false)).Trim();
        var separator = output.LastIndexOf(':');
        if (separator < 0 || !int.TryParse(output.AsSpan(separator + 1), NumberStyles.None,
                CultureInfo.InvariantCulture, out var port) || port is < 1 or > 65535)
            throw new InvalidOperationException($"Could not discover the {service} port: {output}");
        return new Uri($"http://127.0.0.1:{port}/");
    }

    static async Task WaitReadyAsync(Uri address, CancellationToken ct)
    {
        using var client = new HttpClient { BaseAddress = address, Timeout = TimeSpan.FromSeconds(2) };
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                using var response = await client.GetAsync("health/ready", ct).ConfigureAwait(false);
                if (response.IsSuccessStatusCode)
                    return;
            }
            catch (HttpRequestException) { }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested) { }
            await Task.Delay(500, ct).ConfigureAwait(false);
        }
    }

    Task<string> ComposeAsync(CancellationToken ct, params string[] args) =>
        RunAsync(ct, ["compose", "--project-name", _project, "--file", _composeFile, .. args]);

    async Task<string> RunAsync(CancellationToken ct, params string[] args)
    {
        var start = new ProcessStartInfo("docker")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var arg in args)
            start.ArgumentList.Add(arg);
        foreach (var (key, value) in _environment)
            start.Environment[key] = value;

        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start Docker.");
        var stdout = process.StandardOutput.ReadToEndAsync(ct);
        var stderr = process.StandardError.ReadToEndAsync(ct);
        try
        {
            await process.WaitForExitAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }

        var output = await stdout.ConfigureAwait(false);
        var error = await stderr.ConfigureAwait(false);
        if (process.ExitCode != 0)
        {
            foreach (var secret in _environment.Where(static entry => entry.Key.StartsWith("E2E_", StringComparison.Ordinal)))
                error = error.Replace(secret.Value, "[redacted]", StringComparison.Ordinal);
            throw new InvalidOperationException($"Docker command failed (exit {process.ExitCode}): {error}");
        }
        return output;
    }

    static string RequiredImage(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } image
        ? image
        : throw new InvalidOperationException($"{name} must name a locally built host image.");

    static string NewSecret() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
}
