// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;

namespace Cratis.Cli;

/// <summary>
/// Represents the CLI configuration stored in the user's home directory under .cratis.
/// Supports named contexts for connecting to different Chronicle servers.
/// </summary>
public class CliConfiguration
{
    /// <summary>
    /// The name of the default context that cannot be deleted.
    /// </summary>
    public const string DefaultContextName = "default";

    static readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    /// <summary>
    /// Gets or sets the name of the currently active context.
    /// </summary>
    public string? ActiveContext { get; set; }

    /// <summary>
    /// Gets or sets the named contexts.
    /// </summary>
    public IDictionary<string, CliContext> Contexts { get; set; } = new Dictionary<string, CliContext>();

    /// <summary>
    /// Gets or sets the language model configuration used by Cratis tools like Prologue.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public LlmConfiguration? Llm { get; set; }

    /// <summary>
    /// Gets or sets the Direct login selection. This contains no credentials and is independent of Chronicle contexts.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DirectConfiguration? Direct { get; set; }

    /// <summary>
    /// Gets or sets the Cratis Studio connection used by 'cratis build' and 'cratis studio'. It contains no credentials;
    /// the builder token and the Studio sign-in grant are in the operating system's credential store.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StudioConfiguration? Studio { get; set; }

    /// <summary>Gets or sets a registered builder awaiting verification; never used for active tool or builder calls.</summary>
    public StudioConfiguration? PendingStudio { get; set; }

    /// <summary>
    /// Gets the name of the active context, falling back to the default name.
    /// </summary>
    [JsonIgnore]
    public string ActiveContextName => ActiveContext ?? DefaultContextName;

    /// <summary>
    /// Gets the path to the configuration file.
    /// </summary>
    /// <returns>The full path to the config file.</returns>
    public static string GetConfigPath()
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cratis", "config.json");
    }

    /// <summary>
    /// Gets the path to the token cache file for the given cache key.
    /// Use a versioned, hashed key binding the context and client ID to the token endpoint and Chronicle origin.
    /// </summary>
    /// <param name="key">The cache key to derive the file path from.</param>
    /// <returns>The full path to the token cache file.</returns>
    public static string GetTokenCachePath(string key)
    {
        var safeKey = string.Concat(key.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cratis", "tokens", $"{safeKey}.token");
    }

    /// <summary>
    /// Loads the configuration from disk, returning defaults if the file does not exist.
    /// Automatically migrates legacy flat configuration to the new context-based format.
    /// </summary>
    /// <returns>The loaded <see cref="CliConfiguration"/>.</returns>
    public static CliConfiguration Load()
    {
        var path = GetConfigPath();
        if (!File.Exists(path))
        {
            return new CliConfiguration();
        }

        var json = File.ReadAllText(path);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        // Detect legacy flat format: has "defaultServer" or "clientId" but no "contexts".
        if (root.TryGetProperty("defaultServer", out _) || root.TryGetProperty("clientId", out _))
        {
            if (!root.TryGetProperty("contexts", out _))
            {
                return MigrateLegacy(root);
            }
        }

        return JsonSerializer.Deserialize<CliConfiguration>(json, _jsonOptions) ?? new CliConfiguration();
    }

    /// <summary>
    /// Gets the active context, creating the default one if none exists.
    /// </summary>
    /// <returns>The current <see cref="CliContext"/>.</returns>
    public CliContext GetCurrentContext()
    {
        var name = ActiveContext ?? DefaultContextName;
        if (Contexts.TryGetValue(name, out var ctx))
        {
            return ctx;
        }

        ctx = new CliContext();
        Contexts[name] = ctx;
        ActiveContext = name;
        return ctx;
    }

    /// <summary>
    /// Saves the configuration to disk, creating the directory if needed.
    /// </summary>
    public void Save()
    {
        var path = GetConfigPath();
        var directory = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(directory);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        // Preserve a symlinked configuration by replacing its target, on the same filesystem.
        var file = new FileInfo(path);
        if (file.LinkTarget is not null)
        {
            path = file.ResolveLinkTarget(returnFinalTarget: true)!.FullName;
        }

        var json = JsonSerializer.Serialize(this, _jsonOptions);
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        try
        {
            using (var stream = new FileStream(temporary, options))
            using (var writer = new StreamWriter(stream))
            {
                writer.Write(json);
            }

            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            try
            {
                File.Delete(temporary);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A cleanup failure must not hide the original save failure; the configuration is untouched.
            }
        }
    }

    /// <summary>
    /// Migrates a legacy flat config to context-based format.
    /// </summary>
    /// <param name="root">The root JSON element with legacy properties.</param>
    /// <returns>A new <see cref="CliConfiguration"/> with the legacy values in a default context.</returns>
    static CliConfiguration MigrateLegacy(JsonElement root)
    {
        var ctx = new CliContext
        {
            Server = GetStringProperty(root, "defaultServer"),
            EventStore = GetStringProperty(root, "defaultEventStore"),
            Namespace = GetStringProperty(root, "defaultNamespace"),
            ClientId = GetStringProperty(root, "clientId"),
            ClientSecret = GetStringProperty(root, "clientSecret"),
            AccessToken = GetStringProperty(root, "accessToken"),
            TokenExpiry = GetStringProperty(root, "tokenExpiry"),
            TokenServer = GetStringProperty(root, "tokenServer"),
            LoggedInUser = GetStringProperty(root, "loggedInUser")
        };

        var config = new CliConfiguration
        {
            ActiveContext = DefaultContextName,
            Contexts = new Dictionary<string, CliContext> { [DefaultContextName] = ctx }
        };

        // Save the migrated format immediately so we don't re-migrate every load.
        config.Save();
        return config;
    }

    static string? GetStringProperty(JsonElement root, string name)
    {
        if (root.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.String)
        {
            return prop.GetString();
        }

        return null;
    }
}
