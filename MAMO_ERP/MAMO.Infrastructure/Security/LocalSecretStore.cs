using System.Security.Cryptography;
using MAMO.Infrastructure.Persistence;

namespace MAMO.Infrastructure.Security;

public sealed class LocalSecretStore
{
    private readonly AppDataPaths _paths;
    private byte[]? _cachedJwtKey;

    public LocalSecretStore(AppDataPaths paths)
    {
        _paths = paths;
    }

    public byte[] GetOrCreateJwtSigningKey()
    {
        if (_cachedJwtKey is not null)
        {
            return _cachedJwtKey;
        }

        _paths.EnsureDirectoriesCreated();

        if (File.Exists(_paths.JwtSigningKeyPath))
        {
            var stored = File.ReadAllText(_paths.JwtSigningKeyPath).Trim();
            if (!string.IsNullOrWhiteSpace(stored))
            {
                _cachedJwtKey = Convert.FromBase64String(stored);
                return _cachedJwtKey;
            }
        }

        var key = RandomNumberGenerator.GetBytes(32);
        File.WriteAllText(_paths.JwtSigningKeyPath, Convert.ToBase64String(key));
        _cachedJwtKey = key;
        return _cachedJwtKey;
    }
}
