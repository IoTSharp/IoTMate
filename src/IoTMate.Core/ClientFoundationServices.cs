using System.Text;
using System.Text.Json;
using IoTMate.Contracts;

namespace IoTMate.Core;

/// <summary>
/// Resolves local client-owned directories without using a shell or a machine-wide path.
/// </summary>
public static class ClientPathResolver
{
    /// <summary>Returns the paths for the current user.</summary>
    public static ClientPaths ForCurrentUser()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localAppData))
            localAppData = AppContext.BaseDirectory;

        return ForRoot(Path.Combine(localAppData, ProductIdentity.Name));
    }

    /// <summary>Builds a deterministic path set below an explicit root, mainly for tests.</summary>
    public static ClientPaths ForRoot(string rootDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
        string root = Path.GetFullPath(rootDirectory);
        string config = Path.Combine(root, "config");
        string data = Path.Combine(root, "data");
        string cache = Path.Combine(root, "cache");
        string logs = Path.Combine(root, "logs");
        return new ClientPaths(root, config, data, cache, logs, Path.Combine(config, "preferences.json"));
    }
}

/// <summary>
/// Reads and atomically writes non-sensitive local client preferences.
/// </summary>
public sealed class ClientPreferencesStore
{
    /// <summary>Creates a preferences store for the supplied paths.</summary>
    public ClientPreferencesStore(ClientPaths? paths = null)
    {
        Paths = paths ?? ClientPathResolver.ForCurrentUser();
    }

    /// <summary>Paths used by this store.</summary>
    public ClientPaths Paths { get; }

    /// <summary>Loads preferences or returns safe defaults when no file exists.</summary>
    public ClientPreferences Load()
    {
        if (!File.Exists(Paths.PreferencesFile))
            return new ClientPreferences();

        try
        {
            string json = File.ReadAllText(Paths.PreferencesFile, Encoding.UTF8);
            return JsonSerializer.Deserialize(json, IoTMateJsonContext.Default.ClientPreferences)
                ?? new ClientPreferences();
        }
        catch (JsonException)
        {
            return new ClientPreferences();
        }
        catch (IOException)
        {
            return new ClientPreferences();
        }
    }

    /// <summary>Writes preferences through a same-directory temporary file and replacement.</summary>
    public void Save(ClientPreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        Directory.CreateDirectory(Paths.ConfigDirectory);
        string temporaryPath = Paths.PreferencesFile + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            string json = JsonSerializer.Serialize(preferences, IoTMateJsonContext.Default.ClientPreferences);
            File.WriteAllText(temporaryPath, json, new UTF8Encoding(false));
            File.Move(temporaryPath, Paths.PreferencesFile, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }
}

/// <summary>
/// Validates user-selected workspace paths and prevents path escape from a granted root.
/// </summary>
public static class WorkspaceAuthorization
{
    /// <summary>Creates a grant only for an existing directory.</summary>
    public static WorkspaceGrant? CreateGrant(string? path, string? bookmark = null)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
            return null;

        string root = Normalize(path);
        return new WorkspaceGrant(root, bookmark, DateTimeOffset.UtcNow);
    }

    /// <summary>Returns whether a path is the root or a descendant of the grant.</summary>
    public static bool Contains(WorkspaceGrant grant, string path)
    {
        ArgumentNullException.ThrowIfNull(grant);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string root = Normalize(grant.RootPath);
        string candidate = Normalize(path);
        return string.Equals(root, candidate, StringComparison.OrdinalIgnoreCase)
            || candidate.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Normalizes a path without following a reparse point.</summary>
    public static string Normalize(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return Path.GetFullPath(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
    }
}
