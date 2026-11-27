using System.Security.Cryptography;
using System.Text.Json;
using PKForge.Domain;
using PKForge.Infrastructure;

namespace Atlas.Sidecar;

public sealed record ManagedSave(string Id, string Name, string Filename, string OriginalSha256, DateTimeOffset ImportedAt);

/// <summary>One ownership-changing operation, written before anything moves.</summary>
public sealed record Operation(
    string Id, string Kind, string Status, string SaveId, int Box, int Slot,
    string BeforeSha256, string AfterSha256, string PokemonSha256, string? PokemonFormat,
    Guid? BankId, int BankBox, int BankSlot, DateTimeOffset At, int Species = 0,
    Guid IdentityId = default, Fingerprint? Print = null);

internal static class Json
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    public static T? Read<T>(string path) => File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllBytes(path), Options) : default;
    public static void Write<T>(string path, T value) => AtomicFile.Write(path, JsonSerializer.SerializeToUtf8Bytes(value, Options));
}

internal static class Hash
{
    public static string Of(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
}

/// <summary>
/// PKForge's save file access for the desktop. Only Atlas's managed copies are reachable:
/// a document id is a save GUID, never a path, so user files cannot be written.
/// </summary>
public sealed class ManagedSaveAccess(string directory) : ISaveFileAccess
{
    public string PathFor(string id) => Guid.TryParse(id, out var guid)
        ? Path.Combine(directory, guid.ToString("D") + ".sav")
        : throw new InvalidOperationException("Unknown managed save.");

    public ValueTask<ReadOnlyMemory<byte>> ReadAsync(string documentId, CancellationToken cancellationToken = default) =>
        ValueTask.FromResult<ReadOnlyMemory<byte>>(File.ReadAllBytes(PathFor(documentId)));

    public ValueTask WriteAtomicallyAsync(string documentId, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default)
    {
        AtomicFile.Write(PathFor(documentId), bytes.Span);
        return ValueTask.CompletedTask;
    }
}
