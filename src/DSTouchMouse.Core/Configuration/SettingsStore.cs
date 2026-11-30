using System.Text.Json;
using System.Text.Json.Serialization;

namespace DSTouchMouse.Core.Configuration;

public static class SettingsStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string Serialize(Settings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return JsonSerializer.Serialize(settings.Normalize(), SerializerOptions);
    }

    public static Settings Deserialize(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        Settings? parsed = JsonSerializer.Deserialize<Settings>(json, SerializerOptions)
            ?? throw new JsonException("O conteúdo JSON de configurações é nulo.");
        return parsed.Normalize();
    }

    public static SettingsLoadResult Load(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        if (!File.Exists(filePath))
        {
            return new SettingsLoadResult(Settings.Default, false, null, null);
        }

        try
        {
            string json = File.ReadAllText(filePath);
            Settings loaded = Deserialize(json);
            return new SettingsLoadResult(loaded, false, null, null);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or FormatException)
        {
            string backupPath = $"{filePath}.bak";
            File.Move(filePath, backupPath, overwrite: true);

            string warning =
                $"O arquivo de configurações estava corrompido. Um backup foi salvo em \"{backupPath}\" e as configurações padrão foram restauradas.";

            return new SettingsLoadResult(Settings.Default, true, backupPath, warning);
        }
    }

    public static void Save(string filePath, Settings settings)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(settings);

        string? directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string tempPath = $"{filePath}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(tempPath, Serialize(settings));
            File.Move(tempPath, filePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }
}
