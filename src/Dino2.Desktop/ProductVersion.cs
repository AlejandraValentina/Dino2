using System.Reflection;

namespace Dino2.Desktop;

internal static class ProductVersion
{
    private static readonly Assembly ProductAssembly = Assembly.GetEntryAssembly() ?? typeof(ProductVersion).Assembly;
    internal static Version FullVersion => ProductAssembly.GetName().Version ?? new Version(0, 0, 0, 0);
    internal static string SidebarLabel => $"Dino2 {FullVersion.Major}.{FullVersion.Minor}";
    internal static string? Commit
    {
        get
        {
            string? info = ProductAssembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            int separator = info?.LastIndexOf('+') ?? -1;
            return separator >= 0 && separator + 1 < info!.Length ? info[(separator + 1)..] : null;
        }
    }
}
