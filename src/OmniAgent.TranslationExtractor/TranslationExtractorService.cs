using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.TranslationExtractor;

public class TranslationExtractorService : ITransientDependency
{
    private readonly ILogger<TranslationExtractorService> _logger;
    private readonly IConfiguration _configuration;
    private readonly HttpClient _httpClient;

    public TranslationExtractorService(
        ILogger<TranslationExtractorService> logger,
        IConfiguration configuration,
        HttpClient httpClient)
    {
        _logger = logger;
        _configuration = configuration;
        _httpClient = httpClient;
    }

    public async Task RunAsync()
    {
        var basePath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../.."));
        var translationsPath = Path.GetFullPath(Path.Combine(basePath, _configuration["TranslationsPath"]!));

        var excludedFolders = _configuration.GetSection("ExcludedFolders").Get<List<string>>() ?? [];
        var extensions = _configuration.GetSection("Extensions").Get<List<string>>() ?? [];
        var excludedPaths = _configuration.GetSection("ExcludedPaths").Get<List<string>>() ?? [];
        var languages = _configuration.GetSection("Languages").Get<List<string>>()?.Where(s => !s.IsNullOrEmpty()) ?? [];
        var ignoredKeyPrefixes = _configuration.GetSection("IgnoredKeyPrefixes").Get<List<string>>() ?? [];
        var ignoredKeys = _configuration.GetSection("IgnoredKeys").Get<List<string>>() ?? [];

        var list = new DirectoryInfo(basePath).GetFiles("*.*", SearchOption.AllDirectories)
            .Where(m => excludedFolders.All(s => !m.FullName.Contains(s)))
            .Where(m => extensions.Contains(m.Extension))
            .Where(m => excludedPaths.All(ep => !m.Name.Contains(ep)))
            .ToList();

        var extractedTexts = new HashSet<string>();

        void AddTexts(MatchCollection matchesCollection)
        {
            foreach (var group in matchesCollection.Select(x => x.Groups["key"]))
            {
                extractedTexts.Add(group.Value);
            }
        }

        foreach (var fileInfo in list)
        {
            var content = await File.ReadAllTextAsync(fileInfo.FullName, Encoding.UTF8);

            if (!extensions.Contains(fileInfo.Extension))
            {
                continue;
            }

            var regex = new Regex("""(?:L|[Ll]ocalizer|LocalizableString\.Create(?:\<[^\>]+\>)?|LS)[\(\[](?:\s*)?"(?<key>[^"]+)"(?:,|\)|\])""", RegexOptions.Compiled);
            var matches = regex.Matches(content);

            if (matches.Count == 0)
            {
                continue;
            }

            AddTexts(matches);
        }

        extractedTexts.UnionWith(GetEnumLocalizerKeys());

        var jsonFiles = new DirectoryInfo(translationsPath).GetFiles("*.json");
        var translationFiles = languages
            .Join(jsonFiles, l => l, f => Path.GetFileNameWithoutExtension(f.Name), (_, f) => f)
            .ToList();

        if (translationFiles.Count == 0)
        {
            _logger.LogWarning("No translation files found.");
            return;
        }

        var defaultFile = translationFiles.First();
        var defaultJson = JsonConvert.DeserializeObject<JObject>(await File.ReadAllTextAsync(defaultFile.FullName, Encoding.UTF8))
                          ?? throw new Exception("Default translation file is empty.");
        var defaultCulture = defaultJson.Value<string>("culture");
        var defaultJsonTexts = defaultJson.SelectToken("texts")?.ToObject<Dictionary<string, string>>() ?? new Dictionary<string, string>();

        extractedTexts.UnionWith(defaultJsonTexts.Keys.Where(key => ignoredKeys.Contains(key) || ignoredKeyPrefixes.Any(prefix => key.StartsWith(prefix, StringComparison.Ordinal))));

        if (_configuration.GetValue<bool>("ShowUnusedKeys"))
        {
            foreach (var key in defaultJsonTexts.Keys.Where(key => !extractedTexts.Contains(key)))
            {
                _logger.LogInformation("Unused text found: {Key}", key);
            }
        }

        foreach (var translationFile in translationFiles)
        {
            _logger.LogInformation("Translation file in process: {TranslationFile}", translationFile.Name);

            var json = JsonConvert.DeserializeObject<JObject>(await File.ReadAllTextAsync(translationFile.FullName, Encoding.UTF8))
                       ?? throw new Exception("Translation file is empty.");
            var culture = json.Value<string>("culture");

            var translationTexts = json.SelectToken("texts")?.ToObject<Dictionary<string, string>>() ?? new Dictionary<string, string>();

            foreach (var key in extractedTexts)
            {
                var existingText = translationTexts.GetValueOrDefault(key);
                if (!string.IsNullOrEmpty(existingText))
                {
                    continue;
                }

                if (defaultJsonTexts.TryGetValue(key, out var defaultText) && !string.IsNullOrWhiteSpace(defaultText))
                {
                    if (_configuration.GetValue<bool>("EnableAutoTranslation"))
                    {
                        var translation = await TranslateTextAsync(key, defaultText, defaultCulture!, culture!);

                        translationTexts[key] = !string.IsNullOrWhiteSpace(translation) ? translation : string.Empty;
                    }
                    else
                    {
                        translationTexts[key] = string.Empty;
                    }
                }
                else
                {
                    translationTexts[key] = string.Empty;
                }

                if (existingText == null || existingText != translationTexts[key])
                {
                    _logger.LogInformation("New text added: {Key}: {Text}", key, !translationTexts[key].IsNullOrWhiteSpace() ? translationTexts[key] : "NULL");
                }
            }

            foreach (var key in translationTexts.Keys.Where(key => !extractedTexts.Contains(key)))
            {
                _logger.LogInformation("Text removed: {Key}", key);
                translationTexts.Remove(key);
            }

            translationTexts = translationTexts
                .OrderBy(x => string.IsNullOrEmpty(x.Value))
                .ThenBy(x => x.Key, StringComparer.Ordinal)
                .ToDictionary(x => x.Key, x => x.Value);
            json["texts"] = JObject.FromObject(translationTexts);

            await File.WriteAllTextAsync(translationFile.FullName, json.ToString(Formatting.Indented), new UTF8Encoding(false));

            _logger.LogInformation("--------------------------------------------------------");
        }
    }

    private async Task<string> TranslateTextAsync(string key, string text, string sourceLanguage, string targetLanguage)
    {
        Func<string, string> getCultureLanguageCode = culture =>
        {
            return culture switch
            {
                "zh-Hans" => "zh-CN",
                "zh-Hant" => "zh-TW",
                _ => culture
            };
        };

        var response = await _httpClient.GetAsync($"https://translate.googleapis.com/translate_a/single?client=gtx&sl={getCultureLanguageCode(sourceLanguage)}&tl={getCultureLanguageCode(targetLanguage)}&dt=t&q={Uri.EscapeDataString(key + "|" + text)}");
        var responseContent = await response.Content.ReadAsStringAsync();
        try
        {
            var translation = string.Join("", JsonConvert.DeserializeObject<JArray>(responseContent)?.FirstOrDefault()?.Select(j => j.FirstOrDefault()?.Value<string>() ?? string.Empty) ?? []);
            return translation.Split("|", 2).LastOrDefault()?.Trim() ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private List<string> GetEnumLocalizerKeys()
    {
        var assemblyNames = _configuration.GetSection("AssemblyNames").Get<List<string>>() ?? [];

        var enumTypes = assemblyNames
            .Select(Assembly.Load)
            .SelectMany(s => s.GetTypes())
            .Where(p => p.IsEnum)
            .ToList();

        var keys = new List<string>();

        foreach (var enumType in enumTypes)
        {
            foreach (var enumValue in Enum.GetValues(enumType))
            {
                var field = enumType.GetField(enumValue.ToString() ?? string.Empty);

                if (field == null)
                {
                    continue;
                }

                var display = field.GetCustomAttribute<DisplayAttribute>(false);

                if (display == null)
                {
                    continue;
                }

                keys.Add($"Enum:{enumType.Name}.{field.Name}");
            }
        }

        return keys;
    }
}