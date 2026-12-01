using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Hut.Admin;

/// <summary>
/// The memory of the game running in our own emulator, read only (T-078, owner approved).
/// No other program's memory is opened, and nothing here can write to a process.
/// </summary>
public static class OurGame
{
    /// <summary>PROCESS_QUERY_INFORMATION and PROCESS_VM_READ, nothing else.</summary>
    public const uint Access = 0x0400 | 0x0010;

    // Enough to read a program's path; used to tell our emulator from another nhl24.
    private const uint PathOnly = 0x1000;

    /// <summary>The writable memory of the process running <paramref name="program"/>, in blocks.</summary>
    /// <exception cref="IOException">That program is not running, or cannot be opened.</exception>
    public static IEnumerable<byte[]> Memory(string program)
    {
        var id = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(program))
            .Select(p => (uint)p.Id)
            .FirstOrDefault(p =>
            {
                using var asked = OpenProcess(PathOnly, false, p);
                return Runs(asked, program);
            });
        using var process = id == 0 ? null : OpenProcess(Access, false, id);
        // Checked again on the open handle: the number could belong to a new process.
        if (process is null || !Runs(process, program))
        {
            throw new IOException($"Our game is not running, or cannot be opened: {program}");
        }

        const int Block = 16 * 1024 * 1024;
        const int Overlap = 56; // a checksum, the byte before it and the zero after it
        nuint address = 0;
        while (VirtualQueryEx(process, address, out var region, (nuint)Marshal.SizeOf<Region>()) != 0)
        {
            // Committed memory that can be read and written, without guard pages.
            if (region.State == 0x1000 && region.Protect is 0x04 or 0x40)
            {
                for (nuint at = 0; at < region.Size; at += Block - Overlap)
                {
                    var buffer = new byte[(int)nuint.Min(Block, region.Size - at)];
                    if (ReadProcessMemory(process, region.Base + at, buffer, (nuint)buffer.Length, out _))
                    {
                        yield return buffer;
                    }
                }
            }

            address = region.Base + region.Size;
        }
    }

    private static bool Runs(SafeProcessHandle process, string program)
    {
        var path = new StringBuilder(1024);
        var length = path.Capacity;
        return !process.IsInvalid && QueryFullProcessImageName(process, 0, path, ref length)
            && string.Equals(path.ToString(), program, StringComparison.OrdinalIgnoreCase);
    }

    // MEMORY_BASIC_INFORMATION of 64-bit Windows.
    [StructLayout(LayoutKind.Sequential)]
    private struct Region
    {
        public nuint Base;
        public nuint AllocationBase;
        public uint AllocationProtect;
        public ushort PartitionId;
        public nuint Size;
        public uint State;
        public uint Protect;
        public uint Type;
    }

    [DllImport("kernel32.dll")]
    private static extern SafeProcessHandle OpenProcess(uint access, bool inherit, uint id);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(
        SafeProcessHandle process, uint flags, StringBuilder path, ref int length);

    [DllImport("kernel32.dll")]
    private static extern nuint VirtualQueryEx(
        SafeProcessHandle process, nuint address, out Region region, nuint length);

    [DllImport("kernel32.dll")]
    private static extern bool ReadProcessMemory(
        SafeProcessHandle process, nuint address, byte[] buffer, nuint size, out nuint read);
}
