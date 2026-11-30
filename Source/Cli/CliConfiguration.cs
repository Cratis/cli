// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;
using Cratis.Cli.Commands.Direct;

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
        var (config, migrated) = Read();
        return migrated ? UpdateSynchronously((latest, _) => latest) : config;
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
    public void Save() => Save(GetConfigPath());

    internal static Task<T> Update<T>(Func<CliConfiguration, Action, T> update, CancellationToken cancellationToken) =>
        DirectConfigurationStore.Open().Update((latest, save) => Task.FromResult(update(latest, save)), cancellationToken);

    internal static T UpdateSynchronously<T>(Func<CliConfiguration, Action, T> update) =>
        Task.Run(() => Update(update, CancellationToken.None)).GetAwaiter().GetResult();

    internal static CliConfiguration LoadUnderLock()
    {
        var (config, migrated) = Read();
        if (migrated) config.Save();
        return config;
    }

    /// <summary>Saves the configuration at a specified path with private file access.</summary>
    /// <param name="path">The path to the configuration file.</param>
    internal void Save(string path)
    {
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
        if (OperatingSystem.IsWindows())
        {
            WindowsPrivateConfiguration.Write(path, json);
            return;
        }

        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        var options = new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.Write,
            UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite
        };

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

    internal CliContext? FindContextForUpdate(string name)
    {
        if (Contexts.TryGetValue(name, out var context)) return context;
        return ActiveContextName == name ? GetCurrentContext() : null;
    }

    static (CliConfiguration Configuration, bool Migrated) Read()
    {
        var path = GetConfigPath();
        if (!File.Exists(path))
        {
            return (new CliConfiguration(), false);
        }

        var json = File.ReadAllText(path);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        // Detect legacy flat format: has "defaultServer" or "clientId" but no "contexts".
        if (root.TryGetProperty("defaultServer", out _) || root.TryGetProperty("clientId", out _))
        {
            if (!root.TryGetProperty("contexts", out _))
            {
                return (MigrateLegacy(root), true);
            }
        }

        return (JsonSerializer.Deserialize<CliConfiguration>(json, _jsonOptions) ?? new CliConfiguration(), false);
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

        return new CliConfiguration
        {
            ActiveContext = DefaultContextName,
            Contexts = new Dictionary<string, CliContext> { [DefaultContextName] = ctx }
        };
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
