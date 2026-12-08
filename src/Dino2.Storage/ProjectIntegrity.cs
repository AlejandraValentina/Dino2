using System.Security.Cryptography;
using System.Text.Json;

namespace Dino2.Storage;

internal static class ProjectIntegrity
{
    internal static string Digest<T>(T document, JsonSerializerOptions options)
    {
        using var sha = SHA256.Create();
        using (var stream = new CryptoStream(Stream.Null, sha, CryptoStreamMode.Write))
        {
            JsonSerializer.Serialize(stream, document, options);
            stream.FlushFinalBlock();
        }
        return Convert.ToHexString(sha.Hash!);
    }

    internal static void Check<T>(T payload, string? digest, bool required, JsonSerializerOptions options,
        Stream source, string propertyName)
    {
        if (digest is null && !required || digest is not null &&
            (string.Equals(digest, Digest(payload, options), StringComparison.Ordinal) ||
             string.Equals(digest, HistoricalDigest(payload, options, source, propertyName), StringComparison.Ordinal)))
            return;
        throw new InvalidDataException("Los datos guardados deben corresponder al resumen SHA-256 del archivo.");
    }

    private static string? HistoricalDigest<T>(T payload, JsonSerializerOptions options, Stream source, string propertyName)
    {
        source.Position = 0;
        using var raw = JsonDocument.Parse(source);
        if (!raw.RootElement.TryGetProperty(propertyName, out var original)) return null;

        // Older writers calculated the seal without computed properties. Rebuilding the
        // typed model today also adds fields that the older writer could not have hashed.
        var storedProperties = JsonSerializer.SerializeToElement(payload, options);
        using var sha = SHA256.Create();
        using var stream = new CryptoStream(Stream.Null, sha, CryptoStreamMode.Write);
        using var writer = new Utf8JsonWriter(stream);
        WriteHistoricalShape(writer, original, storedProperties);
        writer.Flush();
        stream.FlushFinalBlock();
        return Convert.ToHexString(sha.Hash!);
    }

    private static void WriteHistoricalShape(Utf8JsonWriter writer, JsonElement original, JsonElement stored)
    {
        if (original.ValueKind == JsonValueKind.Object && stored.ValueKind == JsonValueKind.Object)
        {
            writer.WriteStartObject();
            foreach (var property in original.EnumerateObject())
                if (stored.TryGetProperty(property.Name, out var child))
                {
                    writer.WritePropertyName(property.Name);
                    WriteHistoricalShape(writer, property.Value, child);
                }
                else if (stored.EnumerateObject().Any(member => string.Equals(member.Name, property.Name, StringComparison.OrdinalIgnoreCase)))
                {
                    // Preserve aliases the reader accepts without letting them bypass the seal.
                    property.WriteTo(writer);
                }
            writer.WriteEndObject();
        }
        else if (original.ValueKind == JsonValueKind.Array && stored.ValueKind == JsonValueKind.Array &&
            original.GetArrayLength() == stored.GetArrayLength())
        {
            writer.WriteStartArray();
            var typed = stored.EnumerateArray();
            foreach (var element in original.EnumerateArray())
            {
                typed.MoveNext();
                WriteHistoricalShape(writer, element, typed.Current);
            }
            writer.WriteEndArray();
        }
        else writer.WriteRawValue(original.GetRawText());
    }
}
