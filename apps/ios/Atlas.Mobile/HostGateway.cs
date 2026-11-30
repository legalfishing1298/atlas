using System.Text.Json;
using Atlas.Sidecar;

namespace Atlas.Mobile;

/// <summary>
/// The desktop's Rust <c>call</c> and <c>atlas_request</c>, in process: one request at a time, a fresh
/// <see cref="AtlasHost"/> per request (as the desktop starts a fresh sidecar), and the same method allowlist.
/// </summary>
public sealed class HostGateway(string dataDirectory)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Same list as METHODS in apps/desktop/src-tauri/src/main.rs; anything else is refused before the host sees it.</summary>
    public static readonly IReadOnlySet<string> PageMethods = new HashSet<string>
    {
        "state", "pokemon_notes", "set_pokemon_notes", "pokemon_profile", "compatibility", "read_save", "preview_batch",
        "apply_batch", "backups", "preview_restore", "restore_backup", "events", "activate_event", "bank_detail", "release_bank", "restore_released", "purge_released",
    };

    private readonly SemaphoreSlim gate = new(1, 1);
    public string Directory { get; } = dataDirectory;

    /// <summary>A request from the page: allowlisted and size-limited like the desktop.</summary>
    public Task<JsonElement> PageRequestAsync(string method, JsonElement payload)
    {
        if (!PageMethods.Contains(method)) throw new InvalidOperationException("Operation not permitted");
        if (payload.GetRawText().Length > 4096) throw new InvalidOperationException("Request too large");
        return CallAsync(method, payload);
    }

    /// <summary>Native commands only (import, update, export): the page never names these methods.</summary>
    public async Task<JsonElement> CallAsync(string method, object payload)
    {
        var element = payload as JsonElement? ?? JsonSerializer.SerializeToElement(payload, Json);
        await gate.WaitAsync();
        try
        {
            return await Task.Run(async () =>
            {
                // The desktop keeps its collection in <data>/core, separate from any earlier Atlas data.
                using var host = new AtlasHost(Path.Combine(Directory, "core"));
                var result = await host.DispatchAsync(method, element);
                return JsonSerializer.SerializeToElement(result, Json);
            });
        }
        finally { gate.Release(); }
    }
}
