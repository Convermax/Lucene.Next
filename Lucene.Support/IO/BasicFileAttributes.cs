using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Lucene.Support;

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

        if (OperatingSystem.IsLinux())
        {
            byte[] buf = new byte[256];
            if (Statx(AtFdcwd, fileInfo.FullName, 0, StatxIno, buf) != 0)
                return null;
            ulong ino = BitConverter.ToUInt64(buf, 32);
            uint devMajor = BitConverter.ToUInt32(buf, 136);
            uint devMinor = BitConverter.ToUInt32(buf, 140);
            return new LinuxFileKeyId(devMajor, devMinor, ino);
        }

        return null;
    }

    private const uint FileFlagBackupSemantics = 0x02000000;
    private const int AtFdcwd = -100;
    private const uint StatxIno = 0x00000100u;

    private readonly record struct FileKeyId(uint VolumeSerialNumber, ulong FileIndex);
    private readonly record struct LinuxFileKeyId(uint DevMajor, uint DevMinor, ulong Inode);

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

    // Offsets follow Linux UAPI struct statx: stx_ino@32, stx_dev_major@136, stx_dev_minor@140.
    [DllImport("libc", EntryPoint = "statx", SetLastError = true)]
    private static extern int Statx(
        int dirfd,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string pathname,
        int flags,
        uint mask,
        byte[] statxbuf);
}
