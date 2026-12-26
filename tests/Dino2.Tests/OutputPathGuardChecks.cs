internal static class OutputPathGuardChecks
{
    public static void Run()
    {
        string root = Path.Combine(Path.GetTempPath(), "dino2-output-paths-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string linkedDirectory = Path.Combine(root, "linked");
        string targetDirectory = Path.Combine(root, "target");
        Directory.CreateDirectory(targetDirectory);
        bool directoryLinkCreated = false;
        string hardLinkTarget = Path.Combine(root, "hard-link-target.json");
        string hardLinkAlias = Path.Combine(root, "hard-link-alias.json");
        string junctionTarget = Path.Combine(root, "junction-target");
        string junctionAlias = Path.Combine(root, "junction-alias");
        Directory.CreateDirectory(junctionTarget);
        bool junctionCreated = false;
        bool hardLinkCreated = false;
        bool fileSymlinkCreated = false;
        bool directorySymlinkCreated = false;
        try
        {
            string input = Path.Combine(root, "request.json");
            File.WriteAllText(input, "request");
            if (OperatingSystem.IsWindows()) Rejects([input], [Path.Combine(root, ".", "REQUEST.JSON")]);
            Rejects([input], [Path.Combine(root, "new", "..", "request.json")]);
            Rejects([input], [input, Path.Combine(root, "other.json")]);

            if (OperatingSystem.IsWindows())
            {
                File.WriteAllText(hardLinkTarget, "same physical file");
                hardLinkCreated = CreateHardLink(hardLinkAlias, hardLinkTarget, IntPtr.Zero);
                if (hardLinkCreated) Rejects([hardLinkTarget], [hardLinkAlias]);

                junctionCreated = CreateJunction(junctionAlias, junctionTarget);
                if (junctionCreated)
                    Rejects([Path.Combine(junctionTarget, "base.json")], [Path.Combine(junctionAlias, "base.json")]);

                string link = Path.Combine(root, "request-link.json");
                try
                {
                    File.CreateSymbolicLink(link, input);
                    fileSymlinkCreated = true;
                    Rejects([input], [link]);
                }
                catch (UnauthorizedAccessException) { }
                catch (PlatformNotSupportedException) { }
                catch (IOException) { }

                try
                {
                    Directory.CreateSymbolicLink(linkedDirectory, targetDirectory);
                    directoryLinkCreated = true;
                    directorySymlinkCreated = true;
                    Rejects([Path.Combine(targetDirectory, "base.json")], [Path.Combine(linkedDirectory, "base.json")]);
                }
                catch (UnauthorizedAccessException) { }
                catch (PlatformNotSupportedException) { }
                catch (IOException) { }
            }

            string output = Path.Combine(root, "result.json");
            OutputPathGuard.EnsureDistinct([input], [output]);
            OutputPathGuard.EnsureDistinct([input], [Path.Combine(root, "new", "result.json")]);
            using (OutputPathGuard.AcquireOutputLease([output]))
            {
                try
                {
                    using IDisposable conflictingLease = OutputPathGuard.AcquireOutputLease([output]);
                    throw new InvalidOperationException("A simultaneous output lease was granted twice.");
                }
                catch (IOException) { }
            }
            using (OutputPathGuard.AcquireOutputLease([output])) { }
            VerifyCrossProcessLease(output, root);
            string platform = OperatingSystem.IsWindows() ? "" : "windows-alias-tests=not-applicable; ";
            Console.WriteLine($"{platform}hard-link={(hardLinkCreated ? "verified" : "unavailable")}; junction={(junctionCreated ? "verified" : "unavailable")}; file-symlink={(fileSymlinkCreated ? "verified" : "unavailable")}; directory-symlink={(directorySymlinkCreated ? "verified" : "unavailable")}; concurrent-lease=same-process+cross-process-verified");
        }
        finally
        {
            if (directoryLinkCreated) Directory.Delete(linkedDirectory);
            if (junctionCreated) Directory.Delete(junctionAlias);
            Directory.Delete(root, recursive: true);
        }
    }

    private static void VerifyCrossProcessLease(string output, string root)
    {
        string signal = Path.Combine(root, "lease-acquired.signal");
        string host = Environment.ProcessPath ?? throw new InvalidOperationException("Cannot locate test host process.");
        string assembly = System.Reflection.Assembly.GetEntryAssembly()?.Location
            ?? throw new InvalidOperationException("Cannot locate test assembly.");
        var start = new System.Diagnostics.ProcessStartInfo(host)
        {
            UseShellExecute = false,
            CreateNoWindow = true
        };
        if (string.Equals(Path.GetFileNameWithoutExtension(host), "dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(assembly);
        start.ArgumentList.Add("--hold-output-lease");
        start.ArgumentList.Add(output);
        start.ArgumentList.Add(signal);
        using var child = System.Diagnostics.Process.Start(start)
            ?? throw new InvalidOperationException("Could not start lease holder process.");
        try
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(10);
            while (!File.Exists(signal) && !child.HasExited && DateTime.UtcNow < deadline)
                Thread.Sleep(20);
            if (!File.Exists(signal))
                throw new InvalidOperationException($"Child did not acquire output lease ({(child.HasExited ? $"exit={child.ExitCode}" : "still running")}).");
            try
            {
                using IDisposable conflictingLease = OutputPathGuard.AcquireOutputLease([output]);
                throw new InvalidOperationException("A second process acquired an active output lease.");
            }
            catch (IOException) { }
        }
        finally
        {
            if (!child.HasExited) child.Kill(entireProcessTree: true);
            child.WaitForExit(5000);
        }
    }

    private static void Rejects(IReadOnlyList<string> inputs, IReadOnlyList<string> outputs)
    {
        try
        {
            OutputPathGuard.EnsureDistinct(inputs, outputs);
            throw new InvalidOperationException("Expected a colliding output path to be rejected.");
        }
        catch (ArgumentException) { }
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode,
        SetLastError = true)]
    private static extern bool CreateHardLink(string newFileName, string existingFileName, IntPtr securityAttributes);

    private static bool CreateJunction(string junction, string target)
    {
        Directory.CreateDirectory(junction);
        string substitute = @"\??\" + Path.GetFullPath(target);
        string printName = Path.GetFullPath(target);
        byte[] substituteBytes = System.Text.Encoding.Unicode.GetBytes(substitute);
        byte[] printBytes = System.Text.Encoding.Unicode.GetBytes(printName);
        int pathOffset = 0;
        int dataLength = 8 + substituteBytes.Length + 2 + printBytes.Length + 2;
        byte[] buffer = new byte[8 + dataLength];
        BitConverter.GetBytes(0xA0000003).CopyTo(buffer, 0);
        BitConverter.GetBytes((ushort)dataLength).CopyTo(buffer, 4);
        BitConverter.GetBytes((ushort)pathOffset).CopyTo(buffer, 8);
        BitConverter.GetBytes((ushort)substituteBytes.Length).CopyTo(buffer, 10);
        BitConverter.GetBytes((ushort)(substituteBytes.Length + 2)).CopyTo(buffer, 12);
        BitConverter.GetBytes((ushort)printBytes.Length).CopyTo(buffer, 14);
        substituteBytes.CopyTo(buffer, 16 + pathOffset);
        printBytes.CopyTo(buffer, 16 + pathOffset + substituteBytes.Length + 2);
        using var handle = CreateFile(junction, 0x40000000, 7, IntPtr.Zero, 3, 0x02200000, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            Console.WriteLine($"junction-create-error={System.Runtime.InteropServices.Marshal.GetLastWin32Error()}");
            return false;
        }
        const uint FsctlSetReparsePoint = 0x000900A4;
        bool created = DeviceIoControl(handle, FsctlSetReparsePoint, buffer, (uint)buffer.Length,
            IntPtr.Zero, 0, out _, IntPtr.Zero);
        if (!created) Console.WriteLine($"junction-create-error={System.Runtime.InteropServices.Marshal.GetLastWin32Error()}");
        return created;
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode,
        SetLastError = true)]
    private static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string path, uint access, uint share,
        IntPtr security, uint creation, uint flags, IntPtr template);

    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(Microsoft.Win32.SafeHandles.SafeFileHandle device, uint code,
        byte[] input, uint inputLength, IntPtr output, uint outputLength, out uint returned, IntPtr overlapped);
}




