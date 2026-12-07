using System.Security;
using Microsoft.Win32;

namespace AudiAI.Communication.J2534;

/// <summary>
/// Reads <c>HKLM\SOFTWARE\PassThruSupport.04.04</c> from both the 64-bit and 32-bit registry views.
/// Both views must be read: a 64-bit process sees almost nothing here because J2534 drivers are
/// overwhelmingly 32-bit and registered only in the WOW6432Node view.
/// </summary>
public sealed class WindowsJ2534Registry : IJ2534Registry
{
    private const string PassThruKeyPath = @"SOFTWARE\PassThruSupport.04.04";

    public IReadOnlyList<RawJ2534Registration> ReadRegistrations()
    {
        var registrations = new List<RawJ2534Registration>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (view, from32BitView) in new[]
                 {
                     (RegistryView.Registry64, false),
                     (RegistryView.Registry32, true)
                 })
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
                using var root = baseKey.OpenSubKey(PassThruKeyPath);
                if (root is null)
                {
                    continue;
                }

                foreach (var subKeyName in root.GetSubKeyNames())
                {
                    using var subKey = root.OpenSubKey(subKeyName);
                    if (subKey is null)
                    {
                        continue;
                    }

                    var library = subKey.GetValue("FunctionLibrary") as string ?? string.Empty;
                    var name = subKey.GetValue("Name") as string ?? subKeyName;

                    var dedupeKey = library.Length > 0 ? library : $"{name}|{subKeyName}";
                    if (!seen.Add(dedupeKey))
                    {
                        continue;
                    }

                    registrations.Add(new RawJ2534Registration(
                        name,
                        subKey.GetValue("Vendor") as string ?? string.Empty,
                        library,
                        subKey.GetValue("ConfigApplication") as string ?? string.Empty,
                        from32BitView));
                }
            }
            catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
            {
                // Discovery must degrade, never crash the application. The caller reports what was found.
            }
        }

        return registrations;
    }
}
