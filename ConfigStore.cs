using System.Text.Json;
using System.Text.Json.Serialization;
using MegaCrit.Sts2.Core.Logging;

namespace CustomRunConfigs;

public class RunConfig
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    /// <summary>Character model id, e.g. "CHARACTER.IRONCLAD".</summary>
    [JsonPropertyName("character")]
    public string? Character { get; set; }

    [JsonPropertyName("ascension")]
    public int Ascension { get; set; }

    [JsonPropertyName("seed")]
    public string? Seed { get; set; }

    /// <summary>
    /// Modifier keys. A key is the modifier id, plus "|CHARACTER.X" for
    /// per-character CharacterCards entries (see ScreenPatch.ModifierKey).
    /// </summary>
    [JsonPropertyName("modifiers")]
    public List<string> Modifiers { get; set; } = new();
}

/// <summary>
/// Persists configs as JSON in the game's user data dir, next to other mods'
/// config files (mod_configs/CustomRunConfigs.json). That directory is not
/// profile-scoped, so configs survive vanilla/modded profile switching.
/// </summary>
public static class ConfigStore
{
    private static readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };

    private static string FilePath =>
        Path.Combine(Godot.OS.GetUserDataDir(), "mod_configs", "CustomRunConfigs.json");

    public static List<RunConfig> LoadAll()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return new List<RunConfig>();
            }
            return JsonSerializer.Deserialize<List<RunConfig>>(File.ReadAllText(FilePath), _jsonOptions)
                   ?? new List<RunConfig>();
        }
        catch (Exception ex)
        {
            Log.Error($"[CustomRunConfigs] Failed to read {FilePath}: {ex}");
            return new List<RunConfig>();
        }
    }

    /// <summary>Adds a config, replacing any existing config with the same name.</summary>
    public static void Save(RunConfig config)
    {
        List<RunConfig> all = LoadAll();
        all.RemoveAll(c => c.Name == config.Name);
        all.Add(config);
        WriteAll(all);
    }

    public static void Delete(string name)
    {
        List<RunConfig> all = LoadAll();
        all.RemoveAll(c => c.Name == name);
        WriteAll(all);
    }

    private static void WriteAll(List<RunConfig> configs)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(configs, _jsonOptions));
        }
        catch (Exception ex)
        {
            Log.Error($"[CustomRunConfigs] Failed to write {FilePath}: {ex}");
        }
    }
}
