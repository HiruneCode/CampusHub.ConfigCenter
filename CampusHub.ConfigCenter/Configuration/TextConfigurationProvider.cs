namespace CampusHub.ConfigCenter.Configuration;

public class TextConfigurationProvider : FileConfigurationProvider
{
    public TextConfigurationProvider(TextConfigurationSource source)
        : base(source)
    {
    }

    public override void Load(Stream stream)
    {
        using var reader = new StreamReader(stream);
        var data = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        while (ReadMeaningfulLine(reader) is { } key)
        {
            var value = ReadMeaningfulLine(reader) ?? string.Empty;
            data[key] = value;
        }

        Data = data;
    }

    private static string? ReadMeaningfulLine(TextReader reader)
    {
        while (reader.ReadLine() is { } line)
        {
            var trimmed = line.Trim();

            if (trimmed.Length == 0 || trimmed.StartsWith('#'))
            {
                continue;
            }

            return trimmed;
        }

        return null;
    }
}
