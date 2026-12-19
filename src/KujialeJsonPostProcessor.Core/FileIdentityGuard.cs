using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace KujialeJsonPostProcessor.Core;

internal readonly record struct FileIdentity(uint VolumeSerialNumber, ulong FileIndex);

/// <summary>Windows 文件身份守卫：设备路径、短名、junction 与硬链接不能绕过原输入保护。</summary>
internal static class FileIdentityGuard
{
    private const uint QueryMetadataAccess = 0;
    private const uint OpenExisting = 3;
    private const uint BackupSemantics = 0x02000000;
    private const int ErrorFileNotFound = 2;
    private const int ErrorPathNotFound = 3;

    /// <summary>从同一句柄读取原文件字节和身份，避免读取后原路径被替换而失去保护对象。</summary>
    public static byte[] ReadInputBytesAndIdentity(string inputPath, out FileIdentity identity)
    {
        using var stream = new FileStream(inputPath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.SequentialScan);
        identity = GetFileIdentity(stream.SafeFileHandle);
        using var buffer = stream.Length <= int.MaxValue ? new MemoryStream((int)stream.Length) : new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    public static FileIdentity GetFileIdentity(SafeFileHandle handle)
    {
        if (!OperatingSystem.IsWindows()) return default;
        if (!GetFileInformationByHandle(handle, out BY_HANDLE_FILE_INFORMATION info))
        {
            int error = Marshal.GetLastWin32Error();
            throw new IOException("无法读取输入原文件的文件身份。Win32 错误：" + error, new Win32Exception(error));
        }
        return new FileIdentity(info.VolumeSerialNumber, ((ulong)info.FileIndexHigh << 32) | info.FileIndexLow);
    }

    /// <summary>保护 Prepare 时读取的原文件，即使它后来被改名或原路径被另一文件替换。</summary>
    public static void EnsureOriginalInputIsNotOutput(FileIdentity originalInput, string outputPath) =>
        EnsureOutputIsNot(originalInput, outputPath);

    public static void EnsureInputIsNotOutput(string inputPath, string outputPath)
    {
        if (!OperatingSystem.IsWindows()) return;
        if (!TryGetIdentity(inputPath, out FileIdentity input, out int inputError))
            throw IdentityError("无法核验输入原文件的身份，导出已停止。", outputPath, inputError);
        EnsureOutputIsNot(input, outputPath);
    }

    private static void EnsureOutputIsNot(FileIdentity protectedInput, string outputPath)
    {
        if (!OperatingSystem.IsWindows()) return;
        if (!TryGetIdentity(outputPath, out FileIdentity output, out int outputError))
        {
            if (outputError is ErrorFileNotFound or ErrorPathNotFound) return;
            throw IdentityError("无法核验导出目标的身份，导出已停止。", outputPath, outputError);
        }
        if (protectedInput.VolumeSerialNumber == output.VolumeSerialNumber && protectedInput.FileIndex == output.FileIndex)
            throw new ProcessingException("校验导出路径",
                "导出路径与输入原文件指向同一文件（可能使用设备路径、短路径、链接或硬链接）；原文件绝不被修改。",
                filePath: outputPath);
    }

    private static ProcessingException IdentityError(string message, string outputPath, int error) =>
        new("校验导出路径", message + " Win32 错误：" + error,
            filePath: outputPath, innerException: new Win32Exception(error));

    private static bool TryGetIdentity(string path, out FileIdentity identity, out int error)
    {
        identity = default;
        using SafeFileHandle handle = CreateFileW(path, QueryMetadataAccess,
            (uint)(FileShare.ReadWrite | FileShare.Delete), IntPtr.Zero, OpenExisting, BackupSemantics, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            error = Marshal.GetLastWin32Error();
            return false;
        }
        if (!GetFileInformationByHandle(handle, out BY_HANDLE_FILE_INFORMATION info))
        {
            error = Marshal.GetLastWin32Error();
            return false;
        }
        identity = new FileIdentity(info.VolumeSerialNumber, ((ulong)info.FileIndexHigh << 32) | info.FileIndexLow);
        error = 0;
        return true;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BY_HANDLE_FILE_INFORMATION
    {
        public uint FileAttributes;
        public System.Runtime.InteropServices.ComTypes.FILETIME CreationTime;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastAccessTime;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWriteTime;
        public uint VolumeSerialNumber;
        public uint FileSizeHigh;
        public uint FileSizeLow;
        public uint NumberOfLinks;
        public uint FileIndexHigh;
        public uint FileIndexLow;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string fileName, uint desiredAccess, uint shareMode,
        IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle file, out BY_HANDLE_FILE_INFORMATION fileInformation);
}
