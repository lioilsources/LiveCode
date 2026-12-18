// Task 05 — úložiště idempotentních záznamů. Připravené, neměň.

using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;

/// <summary>Záznam pro jeden Idempotency-Key. Fingerprint = otisk těla prvního requestu.</summary>
public abstract record IdempotencyEntry(string Fingerprint);

/// <summary>První request s tímhle klíčem ještě běží.</summary>
public sealed record InProgress(string Fingerprint) : IdempotencyEntry(Fingerprint);

/// <summary>První request doběhl úspěchem: status a tělo k přehrání.</summary>
public sealed record Completed(string Fingerprint, int StatusCode, object? Body) : IdempotencyEntry(Fingerprint);

/// <summary>Singleton v DI. V produkci Redis nebo tabulka s UNIQUE(key).</summary>
public sealed class IdempotencyStore
{
    public ConcurrentDictionary<string, IdempotencyEntry> Entries { get; } = new();

    /// <summary>
    /// Otisk zvalidovaného těla: SHA-256 jeho JSON serializace. Serializuje se record,
    /// ne syrový request, takže na pořadí klíčů a mezerách v JSONu klienta nezáleží.
    /// </summary>
    public static string Fingerprint<T>(T body) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(body)));
}
