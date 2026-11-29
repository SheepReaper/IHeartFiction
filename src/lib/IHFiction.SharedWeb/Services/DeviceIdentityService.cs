using System.Globalization;

namespace IHFiction.SharedWeb.Services;

public sealed class DeviceIdentityService(BrowserProtectedStorageService storage)
{
    private const string StorageKey = "notifications:device-id";

    public async Task<string?> GetOrCreateAsync()
    {
        string? existing = await storage.GetAsync<string>(StorageKey);
        if (!string.IsNullOrWhiteSpace(existing))
        {
            return existing;
        }


        string created = Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture);
        await storage.SetAsync(StorageKey, created);
        return created;
    }
}
