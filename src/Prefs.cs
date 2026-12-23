using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace UIFixes;

internal static class Prefs
{
    private static readonly object Gate = new();
    private static Dictionary<string, int> values;

    private static string FilePath
    {
        get
        {
            string configFile = Plugin.Instance?.Config?.ConfigFilePath;
            string directory = string.IsNullOrEmpty(configFile) ? "." : Path.GetDirectoryName(configFile);
            return Path.Combine(directory ?? ".", "com.tyfon.uifixes.prefs.json");
        }
    }

    public static bool HasKey(string key)
    {
        lock (Gate)
        {
            Load();
            return values.ContainsKey(key);
        }
    }

    public static int GetInt(string key, int defaultValue = 0)
    {
        lock (Gate)
        {
            Load();
            return values.TryGetValue(key, out int value) ? value : defaultValue;
        }
    }

    public static void SetInt(string key, int value)
    {
        lock (Gate)
        {
            Load();
            values[key] = value;
            Save();
        }
    }

    public static void DeleteKey(string key)
    {
        lock (Gate)
        {
            Load();
            if (values.Remove(key))
            {
                Save();
            }
        }
    }

    private static void Load()
    {
        if (values != null)
        {
            return;
        }

        values = [];
        if (!File.Exists(FilePath))
        {
            return;
        }

        try
        {
            var loaded = JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(FilePath));
            if (loaded != null)
            {
                values = loaded;
            }
        }
        catch
        {
            values = [];
        }
    }

    private static void Save()
    {
        try
        {
            string path = FilePath;
            string tempPath = path + ".tmp";
            File.WriteAllText(tempPath, JsonSerializer.Serialize(values));
            File.Copy(tempPath, path, true);
            File.Delete(tempPath);
        }
        catch (Exception ex)
        {
            Plugin.Instance?.Logger?.LogWarning($"Could not save UIFixes prefs: {ex.Message}");
        }
    }
}
