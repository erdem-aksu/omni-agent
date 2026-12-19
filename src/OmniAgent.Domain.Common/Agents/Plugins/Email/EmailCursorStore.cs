using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace OmniAgent.Agents.Plugins.Email;

public class EmailCursorStore
{
    private readonly string _directory;

    public EmailCursorStore(string? directory = null)
    {
        _directory = directory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "OmniAgent",
            "email-cursors"
        );
    }

    public EmailCursor? Load(string key)
    {
        try
        {
            var path = GetPath(key);

            return File.Exists(path)
                ? JsonSerializer.Deserialize<EmailCursor>(File.ReadAllText(path))
                : null;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // ignore
            return null;
        }
    }

    public void Save(string key, EmailCursor cursor)
    {
        Directory.CreateDirectory(_directory);

        var path = GetPath(key);
        var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";

        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(cursor));
        File.Move(temporaryPath, path, overwrite: true);
    }

    private string GetPath(string key) =>
        Path.Combine(
            _directory,
            $"{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key.ToLowerInvariant())))}.json"
        );
}

public record EmailCursor(uint UidValidity, uint LastUid);