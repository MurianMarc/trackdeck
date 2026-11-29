using System.Security.Cryptography;

namespace TrackDeck;

internal sealed class LocalAccount(AssetStore store)
{
    internal const int Iterations = 600_000;
    private const int SaltSize = 16;
    private const int HashSize = 32;

    internal sealed record Credentials(string Username, byte[] Salt, byte[] Hash);

    public bool Exists => store.ReadAccount() is not null;

    public void Create(string username, string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        store.CreateAccount(new Credentials(username, salt, Hash(password, salt)));
    }

    public bool Verify(string username, string password)
    {
        var credentials = store.ReadAccount();
        bool valid = Valid(credentials)
            && CryptographicOperations.FixedTimeEquals(Hash(password, credentials!.Salt), credentials.Hash)
            && username.Equals(credentials.Username, StringComparison.OrdinalIgnoreCase);
        if (valid) store.LogTime("signed_in");
        return valid;
    }

    internal static bool Valid(Credentials? credentials) =>
        credentials is { Salt.Length: SaltSize, Hash.Length: HashSize }
        && !string.IsNullOrWhiteSpace(credentials.Username);

    private static byte[] Hash(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);
}
