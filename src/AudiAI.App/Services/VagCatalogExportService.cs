using System.IO;
using System.Text;
using AudiAI.Core.Models;

namespace AudiAI.App.Services;

/// <summary>
/// Exporterar VCDS-mätblock till textfiler i %LOCALAPPDATA%\AudiAIDiagnostic\exports\.
/// </summary>
public sealed class VagCatalogExportService
{
    private static readonly string ExportDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AudiAIDiagnostic", "exports");

    public VagCatalogExportService()
    {
        Directory.CreateDirectory(ExportDirectory);
    }

    /// <summary>
    /// Exporterar en label-fils mätblock till en textfil.
    /// </summary>
    /// <param name="file">Label-filen att exportera.</param>
    /// <returns>Sökvägen till den skapade exportfilen.</returns>
    public string Export(VagLabelFile file)
    {
        if (file is null)
        {
            throw new ArgumentNullException(nameof(file));
        }

        var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        var safeId = file.Id.Replace("/", "_").Replace("\\", "_");
        var fileName = $"VAG_{safeId}_{timestamp}.txt";
        var path = Path.Combine(ExportDirectory, fileName);

        var sb = new StringBuilder();
        sb.AppendLine($"VAG Label-fil: {file.Id}");
        sb.AppendLine($"Exporterad: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Sökväg: {file.Path}");
        sb.AppendLine($"Grupp: {file.Groups.Count}");
        sb.AppendLine($"Omdirigeringar: {file.Redirects.Count}");
        sb.AppendLine();

        if (file.Groups.Count > 0)
        {
            sb.AppendLine("=== MÄTBLOCK ===");
            foreach (var group in file.Groups)
            {
                sb.AppendLine($"Grupp {group.Number:D3} – {group.Name}");
                foreach (var field in group.Fields)
                {
                    var component = field.Component is { Length: > 0 } ? $" ({field.Component})" : "";
                    var range = field.RangeText is { Length: > 0 } ? $" – {field.RangeText}" : "";
                    sb.AppendLine($"  Fält {field.Index}: {field.Title}{component}{range}");
                }
                sb.AppendLine();
            }
        }

        if (file.Redirects.Count > 0)
        {
            sb.AppendLine("=== OMDIRIGERINGAR ===");
            foreach (var redirect in file.Redirects)
            {
                var readable = redirect.TargetIsReadable ? "läsbar" : "krypterad (.clb)";
                sb.AppendLine($"  {redirect.TargetId} ({readable}) – gäller: {redirect.PartNumber}");
            }
        }

        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    /// <summary>
    /// Hämtar exportkatalogen.
    /// </summary>
    public string GetExportDirectory() => ExportDirectory;
}