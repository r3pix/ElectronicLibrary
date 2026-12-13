using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;

namespace ElectronicLibrary.Infrastructure.Services;

// One user delegation key signs every SAS for hours. Without this cache each SAS (one per thumbnail in a list of
// hundreds) would first ask Storage for a fresh key. Singleton; only used in Azure, where SAS are signed with the
// managed identity (Azurite signs with the account key instead).
public class UserDelegationKeyProvider(BlobServiceClient blobServiceClient, TimeProvider timeProvider)
{
    private static readonly TimeSpan KeyLifetime = TimeSpan.FromHours(6);

    // Renewed this long before it expires, which also keeps every SAS (15 minutes) inside the key's validity.
    private static readonly TimeSpan RenewBefore = TimeSpan.FromHours(1);

    private static readonly TimeSpan ClockSkewMargin = TimeSpan.FromMinutes(5);

    private readonly SemaphoreSlim _lock = new(1, 1);
    private UserDelegationKey? _key;

    public async Task<UserDelegationKey> GetAsync(CancellationToken ct = default)
    {
        if (IsFresh(_key))
            return _key!;

        await _lock.WaitAsync(ct);
        try
        {
            if (IsFresh(_key))
                return _key!;

            var now = timeProvider.GetUtcNow();
            var response = await blobServiceClient.GetUserDelegationKeyAsync(now - ClockSkewMargin, now + KeyLifetime, ct);
            _key = response.Value;
            return _key;
        }
        finally
        {
            _lock.Release();
        }
    }

    private bool IsFresh(UserDelegationKey? key) =>
        key is not null && key.SignedExpiresOn - timeProvider.GetUtcNow() > RenewBefore;
}
