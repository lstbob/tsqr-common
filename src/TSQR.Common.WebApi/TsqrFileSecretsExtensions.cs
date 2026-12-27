using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;

namespace TSQR.Common.WebApi;

/// <summary>
/// Reads settings from one-file-per-key secret files.
/// </summary>
public static class TsqrFileSecretsExtensions
{
    /// <summary>
    /// Adds the files in <paramref name="directory"/> as the last configuration source. The
    /// file name is the setting name, with a double underscore for each colon. A missing
    /// directory is ignored; an unreadable file throws.
    /// </summary>
    public static WebApplicationBuilder AddTsqrFileSecrets(
        this WebApplicationBuilder builder,
        string directory = "/run/secrets")
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        builder.Configuration.Add<FileSecretsConfigurationSource>(source => source.Directory = directory);
        return builder;
    }

    private sealed class FileSecretsConfigurationSource : IConfigurationSource
    {
        public string Directory { get; set; } = string.Empty;

        public IConfigurationProvider Build(IConfigurationBuilder builder) =>
            new FileSecretsConfigurationProvider(Directory);
    }

    private sealed class FileSecretsConfigurationProvider(string directory) : ConfigurationProvider
    {
        public override void Load()
        {
            var data = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            if (Directory.Exists(directory))
            {
                foreach (var path in Directory.EnumerateFiles(directory))
                {
                    var name = Path.GetFileName(path);
                    if (name.StartsWith("..", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    data[name.Replace("__", ConfigurationPath.KeyDelimiter, StringComparison.Ordinal)] =
                        TrimOneLineBreak(File.ReadAllText(path));
                }
            }

            Data = data;
        }

        private static string TrimOneLineBreak(string value)
        {
            if (value.EndsWith("\r\n", StringComparison.Ordinal))
            {
                return value[..^2];
            }

            return value.EndsWith('\n') ? value[..^1] : value;
        }
    }
}
