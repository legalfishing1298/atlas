using System.Text.Json;
using Atlas.Sidecar;

var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
try
{
    var root = Environment.GetEnvironmentVariable("ATLAS_DATA_DIR")
        ?? throw new InvalidOperationException("Atlas data directory is required.");
    var line = Console.ReadLine() ?? throw new InvalidOperationException("Request is required.");
    if (line.Length > 24_000_000) throw new InvalidOperationException("Request exceeds the size limit.");
    var request = JsonSerializer.Deserialize<Request>(line, options) ?? throw new InvalidOperationException("Invalid request.");
    if (request.Version != 1) throw new InvalidOperationException("Unsupported protocol version.");
    // A separate folder: the previous Atlas collection is never opened or migrated.
    using var host = new AtlasHost(Path.Combine(root, "core"));
    var result = await host.DispatchAsync(request.Method, request.Payload);
    Console.WriteLine(JsonSerializer.Serialize(new { version = 1, ok = true, result }, options));
}
catch (Exception error)
{
    Console.WriteLine(JsonSerializer.Serialize(new { version = 1, ok = false, error = error.Message }, options));
    Environment.ExitCode = 1;
}

namespace Atlas.Sidecar
{
    public record Request(int Version, string Method, JsonElement Payload);
}
