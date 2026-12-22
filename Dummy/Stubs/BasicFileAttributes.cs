

using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace J2N;
public class BasicFileAttributes
{
    private FileInfo fileInfo;

    public BasicFileAttributes(FileInfo fileInfo)
    {
        this.fileInfo = fileInfo;
    }

    public FileTime CreationTime()
    {
        return new FileTime(fileInfo.CreationTimeUtc);
    }

    public object? FileKey()
    {
        if (OperatingSystem.IsWindows())
        {
            using SafeFileHandle handle = CreateFileW(
                fileInfo.FullName,
                0,
                FileShare.ReadWrite | FileShare.Delete,
                IntPtr.Zero,
                FileMode.Open,
                FileFlagBackupSemantics,
                IntPtr.Zero);
            if (handle.IsInvalid)
                return null;
            if (!GetFileInformationByHandle(handle, out BY_HANDLE_FILE_INFORMATION info))
                return null;
            ulong index = ((ulong)info.nFileIndexHigh << 32) | info.nFileIndexLow;
            return new FileKeyId(info.dwVolumeSerialNumber, index);
        }

        return null;
    }

    private const uint FileFlagBackupSemantics = 0x02000000;

    private readonly record struct FileKeyId(uint VolumeSerialNumber, ulong FileIndex);

    [StructLayout(LayoutKind.Sequential)]
    private struct BY_HANDLE_FILE_INFORMATION
    {
        public uint dwFileAttributes;
        public uint ftCreationTimeLow;
        public uint ftCreationTimeHigh;
        public uint ftLastAccessTimeLow;
        public uint ftLastAccessTimeHigh;
        public uint ftLastWriteTimeLow;
        public uint ftLastWriteTimeHigh;
        public uint dwVolumeSerialNumber;
        public uint nFileSizeHigh;
        public uint nFileSizeLow;
        public uint nNumberOfLinks;
        public uint nFileIndexHigh;
        public uint nFileIndexLow;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(
        string lpFileName,
        uint dwDesiredAccess,
        FileShare dwShareMode,
        IntPtr lpSecurityAttributes,
        FileMode dwCreationDisposition,
        uint dwFlagsAndAttributes,
        IntPtr hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetFileInformationByHandle(
        SafeFileHandle hFile,
        out BY_HANDLE_FILE_INFORMATION lpFileInformation);
}