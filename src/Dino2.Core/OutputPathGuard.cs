using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Security.Cryptography;
using System.Text;

/// <summary>Rejects output paths which resolve to inputs or to another output file.</summary>
public static class OutputPathGuard
{
    private const uint OpenExisting = 3;
    private const uint FileFlagBackupSemantics = 0x02000000;

    public static void EnsureDistinct(IReadOnlyList<string> inputs, IReadOnlyList<string> outputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(outputs);
        var occupied = new HashSet<string>(PathComparer);
        foreach (string input in inputs)
            occupied.Add(Resolve(input));

        foreach (string output in outputs)
        {
            string resolved = Resolve(output);
            if (!occupied.Add(resolved))
                throw new ArgumentException($"La ruta de salida coincide con una entrada u otra salida: {output}");
        }
    }

    public static void EnsureUniqueOutputs(IReadOnlyList<string> outputs)
    {
        ArgumentNullException.ThrowIfNull(outputs);
        var occupied = new HashSet<string>(PathComparer);
        foreach (string output in outputs)
        {
            string resolved = Resolve(output);
            if (!occupied.Add(resolved))
                throw new ArgumentException($"Dos rutas de salida coinciden: {output}");
        }
    }

    /// <summary>Obtains an OS-enforced exclusive lease for a set of output paths across processes.</summary>
    public static IDisposable AcquireOutputLease(IReadOnlyList<string> outputs)
    {
        ArgumentNullException.ThrowIfNull(outputs);
        var keys = outputs.SelectMany(LeaseKeys).Distinct(PathComparer)
            .OrderBy(p => p, PathComparer).ToArray();
        string directory = Path.Combine(Path.GetTempPath(), "Dino2", "output-leases");
        Directory.CreateDirectory(directory);
        var leases = new List<FileStream>(keys.Length);
        try
        {
            foreach (string key in keys)
            {
                string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
                leases.Add(new FileStream(Path.Combine(directory, hash + ".lock"), FileMode.OpenOrCreate,
                    FileAccess.ReadWrite, FileShare.None));
            }
            return new OutputLease(leases);
        }
        catch (IOException ex)
        {
            foreach (var lease in leases) lease.Dispose();
            throw new IOException("Otra ejecución está reemplazando simultáneamente uno de estos resultados.", ex);
        }
    }

    private static IEnumerable<string> LeaseKeys(string path)
    {
        string fullPath = Path.GetFullPath(path);
        bool exists = Path.Exists(fullPath);
        yield return "path:" + ResolveExistingOrParent(fullPath);
        if (exists) yield return "physical:" + Resolve(fullPath);
    }

    private static string ResolveExistingOrParent(string fullPath)
    {
        if (!OperatingSystem.IsWindows()) return fullPath;
        if (Path.Exists(fullPath)) return ResolveExisting(fullPath, physicalIdentity: false);
        string? parent = Path.GetDirectoryName(fullPath);
        while (!string.IsNullOrEmpty(parent) && !Directory.Exists(parent)) parent = Path.GetDirectoryName(parent);
        if (string.IsNullOrEmpty(parent)) return fullPath;
        return Path.GetFullPath(Path.Combine(ResolveExisting(parent, physicalIdentity: false), Path.GetRelativePath(parent, fullPath)));
    }

    private sealed class OutputLease(List<FileStream> streams) : IDisposable
    {
        public void Dispose()
        {
            foreach (var stream in streams) stream.Dispose();
            streams.Clear();
        }
    }

    private static string Resolve(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("Las rutas de entrada y salida no pueden estar vacías.");

        string fullPath = Path.GetFullPath(path);
        if (!OperatingSystem.IsWindows()) return fullPath;
        string? existing = File.Exists(fullPath) || Directory.Exists(fullPath) || Path.Exists(fullPath) ? ResolveExisting(fullPath) : null;
        if (existing is not null)
            return existing;

        string? parent = Path.GetDirectoryName(fullPath);
        string fileName = Path.GetFileName(fullPath);
        while (!string.IsNullOrEmpty(parent) && !Directory.Exists(parent))
        {
            string? next = Path.GetDirectoryName(parent);
            if (next == parent)
                break;
            parent = next;
        }

        if (string.IsNullOrEmpty(parent))
            return fullPath;

        string resolvedParent = ResolveExisting(parent, physicalIdentity: false);
        string relative = Path.GetRelativePath(parent, fullPath);
        return Path.GetFullPath(Path.Combine(resolvedParent, relative));
    }

    private static StringComparer PathComparer => OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private static string ResolveExisting(string path, bool physicalIdentity = true)
    {
        using SafeFileHandle handle = CreateFile(path, 0, 7, IntPtr.Zero, OpenExisting,
            FileFlagBackupSemantics, IntPtr.Zero);
        if (handle.IsInvalid)
            throw new IOException($"No se pudo resolver la ruta física: {path}", Marshal.GetExceptionForHR(Marshal.GetLastWin32Error()));

        var buffer = new char[32768];
        uint length = GetFinalPathNameByHandle(handle, buffer, (uint)buffer.Length, 0);
        if (length == 0 || length >= buffer.Length)
            throw new IOException($"No se pudo resolver la ruta física: {path}", Marshal.GetExceptionForHR(Marshal.GetLastWin32Error()));
        if (physicalIdentity && GetFileInformationByHandle(handle, out var information))
            return $"id:{information.VolumeSerialNumber:X8}:{information.FileIndexHigh:X8}{information.FileIndexLow:X8}";
        string finalPath = new(buffer, 0, (int)length);
        return finalPath.StartsWith("\\\\?\\", StringComparison.Ordinal) ? finalPath[4..] : finalPath;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string fileName, uint desiredAccess, uint shareMode,
        IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetFinalPathNameByHandle(SafeFileHandle file, [Out] char[] filePath,
        uint filePathLength, uint flags);

    [StructLayout(LayoutKind.Sequential)]
    private struct ByHandleFileInformation
    {
        public uint FileAttributes;
        public System.Runtime.InteropServices.ComTypes.FILETIME CreationTime, LastAccessTime, LastWriteTime;
        public uint VolumeSerialNumber, FileSizeHigh, FileSizeLow, NumberOfLinks, FileIndexHigh, FileIndexLow;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle handle, out ByHandleFileInformation information);
}




