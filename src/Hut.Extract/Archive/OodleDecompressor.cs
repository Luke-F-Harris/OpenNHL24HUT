using System.Runtime.InteropServices;

namespace Hut.Extract.Archive;

/// <summary>The Oodle library is not set, not there, or cannot be used. The message says what to do.</summary>
public sealed class OodleLibraryException(string message) : Exception(message);

/// <summary>
/// Unpacks the game's compressed blocks with the owner's own Oodle library (design 3.9, R-009).
/// The library is loaded from the path given, in place: it is never copied, and no part of it
/// is in this repository. The call is OodleLZ_Decompress with the settings the t036 reader used.
/// </summary>
public sealed class OodleDecompressor : IBlockDecompressor, IDisposable
{
    /// <summary>The block codes the game uses for Oodle (R-009).</summary>
    private static readonly int[] OodleCodes = [0x11, 0x15, 0x19];

    private readonly nint _library;
    private readonly DecompressFunction _decompress;

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate long DecompressFunction(
        byte[] packed, long packedSize, byte[] raw, long rawSize, int fuzzSafe, int checkCrc, int verbosity,
        nint decoderBufferBase, long decoderBufferSize, nint callback, nint callbackData, nint decoderMemory,
        long decoderMemorySize, int threadPhase);

    private OodleDecompressor(nint library, DecompressFunction decompress)
    {
        _library = library;
        _decompress = decompress;
    }

    /// <summary>Loads the library at <paramref name="path"/> (the setting extract.oodle_library).</summary>
    /// <exception cref="OodleLibraryException">The path is empty, the file is missing, or it cannot be loaded.</exception>
    public static OodleDecompressor Open(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new OodleLibraryException(
                "Unpacking needs an Oodle library that you already have (for example oo2core_9_win64.dll from a Steam game). "
                + "Set \"extract.oodle_library\" in config\\hut.jsonc to its full path. It is used where it is and never copied.");
        }

        if (!File.Exists(path))
        {
            throw new OodleLibraryException(
                $"The Oodle library '{path}' (setting extract.oodle_library in config\\hut.jsonc) does not exist. "
                + "Set the setting to the full path of a library you already have.");
        }

        if (!NativeLibrary.TryLoad(path, out var library))
        {
            throw new OodleLibraryException(
                $"The Oodle library '{path}' (setting extract.oodle_library in config\\hut.jsonc) could not be loaded. "
                + "It must be a 64-bit Windows Oodle library such as oo2core_9_win64.dll.");
        }

        if (!NativeLibrary.TryGetExport(library, "OodleLZ_Decompress", out var export))
        {
            NativeLibrary.Free(library);
            throw new OodleLibraryException(
                $"The file '{path}' (setting extract.oodle_library in config\\hut.jsonc) is a library, but not an Oodle library: it has no OodleLZ_Decompress.");
        }

        return new OodleDecompressor(library, Marshal.GetDelegateForFunctionPointer<DecompressFunction>(export));
    }

    public byte[] Decompress(int code, byte[] packed, int rawSize)
    {
        if (Array.IndexOf(OodleCodes, code) < 0)
        {
            throw new ArchiveFormatException($"a block has the compression code 0x{code:x}, which is not an Oodle code");
        }

        var raw = new byte[rawSize];
        var got = _decompress(packed, packed.Length, raw, rawSize, 1, 0, 0, 0, 0, 0, 0, 0, 0, 3);
        if (got != rawSize)
        {
            throw new ArchiveFormatException($"Oodle returned {got} for a block, expected {rawSize} bytes");
        }

        return raw;
    }

    public void Dispose() => NativeLibrary.Free(_library);
}
