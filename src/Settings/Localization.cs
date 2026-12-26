using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using BepInEx.Configuration;

namespace UIFixes;

internal static class Localization
{
    public const string AutoLanguage = "Auto";
    public const string DefaultLanguage = "en";

    private static readonly Dictionary<string, string> FallbackStrings = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, string> ActiveStrings = new(StringComparer.OrdinalIgnoreCase);
    private static readonly List<string> AvailableLanguages = [];
    private static string _localesDirectory = string.Empty;

    public static string ActiveLanguage { get; private set; } = DefaultLanguage;

    public static void Initialize()
    {
        var assemblyDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? string.Empty;
        var directLocales = Path.Combine(assemblyDir, "locales");
        var subfolderLocales = Path.Combine(assemblyDir, "Tyfon.UIFixes", "locales");

        _localesDirectory = Directory.Exists(directLocales)
            ? directLocales
            : Directory.Exists(subfolderLocales)
                ? subfolderLocales
                : directLocales;

        DiscoverLanguages();
        LoadLocale(DefaultLanguage, FallbackStrings);
    }

    public static string[] GetLanguageOptions()
    {
        var options = new List<string> { AutoLanguage };
        foreach (var lang in AvailableLanguages)
        {
            if (!options.Any(o => string.Equals(o, lang, StringComparison.OrdinalIgnoreCase)))
            {
                options.Add(lang);
            }
        }

        if (!options.Any(o => string.Equals(o, DefaultLanguage, StringComparison.OrdinalIgnoreCase)))
        {
            options.Add(DefaultLanguage);
        }

        return [.. options];
    }

    public static void SetLanguage(string configuredLanguage)
    {
        var resolved = ResolveLanguage(configuredLanguage);
        ActiveLanguage = resolved;

        ActiveStrings.Clear();
        if (!string.Equals(resolved, DefaultLanguage, StringComparison.OrdinalIgnoreCase))
        {
            LoadLocale(resolved, ActiveStrings);
        }
    }

    public static string Get(string key, string fallback)
    {
        if (ActiveStrings.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        if (FallbackStrings.TryGetValue(key, out var fallbackValue) && !string.IsNullOrWhiteSpace(fallbackValue))
        {
            return fallbackValue;
        }

        return fallback;
    }

    public static void ApplyToConfigs(IEnumerable<ConfigEntryBase> entries)
    {
        foreach (var entry in entries)
        {
            var attrs = entry.GetAttributes();
            if (attrs == null)
            {
                continue;
            }

            var section = entry.Definition.Section;
            var key = entry.Definition.Key;
            var defaultDesc = entry.Description?.Description ?? string.Empty;

            attrs.Category = Get($"section:{section}", section);
            attrs.DispName = Get($"entry:{key}.name", key);
            attrs.Description = Get($"entry:{key}.description", defaultDesc);
        }
    }

    private static void DiscoverLanguages()
    {
        AvailableLanguages.Clear();

        if (!Directory.Exists(_localesDirectory))
        {
            AvailableLanguages.Add(DefaultLanguage);
            return;
        }

        foreach (var file in Directory.GetFiles(_localesDirectory, "*.json", SearchOption.TopDirectoryOnly))
        {
            var code = Path.GetFileNameWithoutExtension(file);
            if (!string.IsNullOrWhiteSpace(code) &&
                !string.Equals(code, AutoLanguage, StringComparison.OrdinalIgnoreCase))
            {
                AvailableLanguages.Add(code);
            }
        }

        AvailableLanguages.Sort(StringComparer.OrdinalIgnoreCase);
        if (!AvailableLanguages.Any(l => string.Equals(l, DefaultLanguage, StringComparison.OrdinalIgnoreCase)))
        {
            AvailableLanguages.Insert(0, DefaultLanguage);
        }
    }

    private static string ResolveLanguage(string configuredLanguage)
    {
        if (!string.IsNullOrWhiteSpace(configuredLanguage) &&
            !string.Equals(configuredLanguage, AutoLanguage, StringComparison.OrdinalIgnoreCase))
        {
            var exact = FindAvailable(configuredLanguage);
            if (exact != null)
            {
                return exact;
            }
        }

        var culture = CultureInfo.CurrentUICulture;
        var candidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(culture.Name))
        {
            candidates.Add(culture.Name);
        }

        if (culture.Name.StartsWith("zh-Hans", StringComparison.OrdinalIgnoreCase) ||
            culture.Name.Equals("zh-SG", StringComparison.OrdinalIgnoreCase) ||
            culture.Name.Equals("zh", StringComparison.OrdinalIgnoreCase))
        {
            candidates.Add("zh-CN");
        }

        if (!string.IsNullOrWhiteSpace(culture.TwoLetterISOLanguageName))
        {
            candidates.Add(culture.TwoLetterISOLanguageName);
            if (culture.TwoLetterISOLanguageName.Equals("zh", StringComparison.OrdinalIgnoreCase))
            {
                candidates.Add("zh-CN");
            }
        }

        foreach (var candidate in candidates)
        {
            var match = FindAvailable(candidate);
            if (match != null)
            {
                return match;
            }
        }

        return DefaultLanguage;
    }

    private static string FindAvailable(string code)
    {
        return AvailableLanguages.FirstOrDefault(l => string.Equals(l, code, StringComparison.OrdinalIgnoreCase));
    }

    private static void LoadLocale(string languageCode, Dictionary<string, string> target)
    {
        target.Clear();
        if (string.IsNullOrWhiteSpace(_localesDirectory))
        {
            return;
        }

        var path = Path.Combine(_localesDirectory, $"{languageCode}.json");
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            var json = File.ReadAllText(path);
            var parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
            if (parsed == null)
            {
                return;
            }

            foreach (var kvp in parsed)
            {
                if (!string.IsNullOrWhiteSpace(kvp.Key) && kvp.Value != null)
                {
                    target[kvp.Key] = kvp.Value;
                }
            }
        }
        catch (Exception ex)
        {
            Plugin.Instance?.Log?.LogWarning($"Failed to load locale '{languageCode}' from '{path}': {ex.Message}");
        }
    }
}
