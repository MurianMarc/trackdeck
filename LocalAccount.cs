using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace TrackDeck;

internal sealed class LocalAccount(string path)
{
    private const int Iterations = 600_000;
    private const int SaltSize = 16;
    private const int HashSize = 32;

    private sealed record Credentials(string Username, byte[] Salt, byte[] Hash);

    public bool Exists => File.Exists(path);

    public void Create(string username, string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var credentials = new Credentials(username, salt, Hash(password, salt));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(credentials));
            File.Move(temporary, path);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    public bool Verify(string username, string password)
    {
        var credentials = JsonSerializer.Deserialize<Credentials>(File.ReadAllText(path));
        if (credentials is not { Salt.Length: SaltSize, Hash.Length: HashSize }
            || string.IsNullOrWhiteSpace(credentials.Username))
            throw new JsonException("Invalid local account.");

        var hash = Hash(password, credentials.Salt);
        return CryptographicOperations.FixedTimeEquals(hash, credentials.Hash)
            && username.Equals(credentials.Username, StringComparison.OrdinalIgnoreCase);
    }

    private static byte[] Hash(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);
}
