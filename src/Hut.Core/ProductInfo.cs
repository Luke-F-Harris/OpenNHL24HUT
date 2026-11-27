using System.Reflection;

namespace Hut.Core;

/// <summary>Facts about this build of the project.</summary>
public static class ProductInfo
{
    /// <summary>
    /// The project version as set in Directory.Build.props, for example "0.1.0".
    /// The build appends "+commit" to the stored value; that suffix is removed here.
    /// </summary>
    public static string Version { get; } = ReadVersion();

    private static string ReadVersion()
    {
        var stored = typeof(ProductInfo).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
        var suffix = stored.IndexOf('+');
        return suffix < 0 ? stored : stored[..suffix];
    }
}
