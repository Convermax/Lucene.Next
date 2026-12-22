using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Metadata.Ecma335;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public static class Files
{
    public static void Copy(FileSystemInfo source, FileSystemInfo target)
    {
        if (source is DummyFileSystemInfo || target is DummyFileSystemInfo)
        {
            using var input = NewInputStream(source);
            using var output = NewOutputStream(target, OpenOption.WRITE, OpenOption.CREATE_NEW);
            input.CopyTo(output);
            return;
        }
        if (Exists(target))
            throw new FileAlreadyExistsException($"File already exists {target.FullName}");
        File.Copy(source.FullName, target.FullName, overwrite: false);
    }

    public static void CreateDirectories(FileSystemInfo path)
    {
        if (path is DirectoryInfo di)
            di.Create();
        else
            new DirectoryInfo(path.ToAbsolutePath().ToString()).Create();
    }

    public static void CreateDirectories(object value)
    {
        throw new NotImplementedException();
    }

    public static void CreateDirectory(FileSystemInfo f)
    {
        if (f.Exists)
            throw new System.IO.IOException("Directory already exists " + f.FullName);

		if (f is DirectoryInfo di)
            di.Create();
        else
            new DirectoryInfo(f.ToAbsolutePath().ToString()).Create();
    }

    public static FileSystemInfo CreateFile(FileSystemInfo lockFile)
    {
        File.Create(lockFile.FullName).Dispose();
        return lockFile;
    }

    public static FileSystemInfo CreateTempDirectory(string path)
    {
        return Directory.CreateTempSubdirectory(path);
    }

    public static DirectoryInfo CreateTempDirectory(DirectoryInfo di, string path)
    {
        return Directory.CreateTempSubdirectory(Path.Combine(di.ToAbsolutePath().ToString(), path));
    }
    public static FileSystemInfo CreateTempFile(FileSystemInfo dir, object value1, object value2)
    {
        throw new NotImplementedException();
    }

    public static void Delete(FileSystemInfo file)
    {
        if (File.Exists(file.FullName))
        {
            File.Delete(file.FullName);
        }
        else if (Directory.Exists(file.FullName))
        {
            Directory.Delete(file.FullName);
        }
        else
        {
            throw new FileNotFoundException(file.FullName);
        }
    }

    public static void DeleteIfExists(FileSystemInfo file)
    {
        if (!File.Exists(file.FullName))
            return;
        File.Delete(file.FullName);
    }

    public static bool Exists(FileSystemInfo location)
    {
        return File.Exists(location.FullName) || Directory.Exists(location.FullName);
    }

    public static BasicFileAttributeView GetFileAttributeView(FileSystemInfo existing, Type type)
    {
        throw new NotImplementedException();
    }

    public static bool IsDirectory(FileSystemInfo path)
    {
        if (!Directory.Exists(path.FullName))
            return false;
        return File.GetAttributes(path.FullName).HasFlag(FileAttributes.Directory);
    }

    public static bool IsRegularFile(FileSystemInfo directoryInfo)
    {
        throw new NotImplementedException();
    }

    public static void Move(FileSystemInfo v1, FileSystemInfo v2, object aTOMIC_MOVE)
    {
        File.Move(v1.FullName, v2.FullName);
    }

    public static void Move(FileSystemInfo file, FileSystemInfo target)
    {
        throw new NotImplementedException();
    }

    public static StreamReader NewBufferedReader(FileSystemInfo stopwords, Encoding uTF_8)
    {
        // Java reports malformed input and keeps a byte order mark as a character.
        var encoding = uTF_8 is UTF8Encoding ? new UTF8Encoding(false, true) : Encoding.GetEncoding(uTF_8.CodePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
        return new StreamReader(NewInputStream(stopwords), encoding, detectEncodingFromByteOrderMarks: false);
    }

    public static StreamReader NewBufferedReader(FileSystemInfo directoryInfo)
    {
        return NewBufferedReader(directoryInfo, Encoding.UTF8);
    }

    public static TextWriter NewBufferedWriter(FileSystemInfo directoryInfo, Encoding uTF_8)
    {
        return new StreamWriter(new BufferedStream(File.OpenWrite(directoryInfo.FullName)), uTF_8);
    }

    public static SeekableByteChannel NewByteChannel(FileSystemInfo file, params OpenOption[] options)
    {
        throw new NotImplementedException();
    }

    public static DirectoryStream<FileSystemInfo> NewDirectoryStream(FileSystemInfo dir)
    {
        return NewDirectoryStream(dir, "*");
    }

    public static DirectoryStream<FileSystemInfo> NewDirectoryStream(FileSystemInfo dir, string v)
    {
        var entries = new DirectoryInfo(dir.ToUri().LocalPath).GetFileSystemInfos(v)
            .Select(v => (FileSystemInfo)v)
            .ToList();
        return new DirectoryStream<FileSystemInfo>(entries);
    }

    public static FileStream NewInputStream(FileSystemInfo path, params OpenOption[] options)
    {
        if (options.Length == 0)
            return new FileStream(path.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 0);

        return new FileStream(path.FullName, ToMode(options), ToAccess(options), FileShare.ReadWrite, 0);
    }
    public static Stream NewOutputStream(FileSystemInfo directoryInfo, params OpenOption[] options)
    {
        try
        {
            if (options.Length == 0)
                return NewOutputStream(directoryInfo);
            return File.Open(directoryInfo.FullName, ToMode(options), ToAccess(options), FileShare.Read);
        } 
        catch(IOException ioe) when (ioe.HResult == unchecked((int)0x80070050))
        {
            throw new FileAlreadyExistsException($"File already exists {directoryInfo.FullName}", ioe)
            {
                HResult = ioe.HResult
            };
        }
    }

    private static FileAccess ToAccess(OpenOption[] options)
    {
        var filtered = options.Where(o => o != OpenOption.CREATE_NEW && o != OpenOption.CREATE);
        var item = filtered.Single();
        switch (item)
        {
            case OpenOption.READ:
                return FileAccess.Read;
            case OpenOption.WRITE:
                return FileAccess.Write;
            default:
                throw new NotImplementedException(Convert.ToString(item));
        }
    }

    private static FileMode ToMode(OpenOption[] options)
    {

        var filtered = options.Where(o => o != OpenOption.READ && o != OpenOption.WRITE).ToArray();
        if (options.Length == 1 && options.Contains(OpenOption.READ))
            return FileMode.Open; 
        if (options.Length == 1 && options.Contains(OpenOption.WRITE))
            return FileMode.Open;
        if (filtered.Length == 0)
            return FileMode.Create;
        switch (filtered.Single())
        {
            case OpenOption.CREATE_NEW:
                return FileMode.CreateNew;
            // Java's CREATE opens an existing file as is; truncating is TRUNCATE_EXISTING's job. A
            // truncated write.lock changes its ctime, which Linux .NET reports as the creation time
            // NativeFSLock checks.
            case OpenOption.CREATE:
                return FileMode.OpenOrCreate;
            default:
                throw new NotImplementedException();
        }
    }

    public static Stream NewOutputStream(FileSystemInfo path)
    {
        if (path is DummyFileSystemInfo dfi)
            return dfi.GetFileSystem().Provider().NewOutputStream(path);
        return File.Open(path.FullName, FileMode.Create, FileAccess.Write, FileShare.Read);
    }

    public static byte[] ReadAllBytes(FileSystemInfo output)
    {
        throw new NotImplementedException();
    }

    public static IList<string> ReadAllLines(FileSystemInfo forkArgsPath, Charset uTF_8)
    {
        throw new NotImplementedException();
    }
    public static IList<string> ReadAllLines(FileSystemInfo forkArgsPath)
    {
        throw new NotImplementedException();
    }


    public static BasicFileAttributes ReadAttributes(FileSystemInfo realPath, Type type)
    {
        return new BasicFileAttributes(new FileInfo(realPath.FullName));
    }

    public static long Size(FileSystemInfo value)
    {
        return new FileInfo(value.FullName).Length;
    }

    public static void WalkFileTree<T>(FileSystemInfo location, FileVisitor<T> visitor)
    {
        if(location is DirectoryInfo preDir)
            visitor.PreVisitDirectory(preDir, new BasicFileAttributes(new FileInfo(location.FullName)));
        foreach (var dir in Directory.GetDirectories(location.FullName))
        {
            var res = new DirectoryInfo(dir);
            WalkFileTree<T>(res, visitor);
        }
        foreach (var dir in Directory.GetFiles(location.FullName))
        {
            visitor.VisitFile(new DirectoryInfo(dir), new BasicFileAttributes(new FileInfo(dir)));
        }
        if (location is DirectoryInfo postDir)
            visitor.PostVisitDirectory(postDir, null);
    }

    public static bool IsWritable(FileSystemInfo path)
    {
        if (!Exists(path))
            return false;
        if (OperatingSystem.IsWindows())
            return Directory.Exists(path.FullName) || !File.GetAttributes(path.FullName).HasFlag(FileAttributes.ReadOnly);
        return UnixAccess(path.FullName, 2) == 0;
    }

    [System.Runtime.InteropServices.DllImport("libc", EntryPoint = "access")]
    private static extern int UnixAccess([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPUTF8Str)] string path, int mode);

    public static Stream<DirectoryInfo> Walk(DirectoryInfo dicPath)
    {
        throw new NotImplementedException();
    }

    public static bool IsReadable(FileSystemInfo dataPath)
    {
        throw new NotImplementedException();
    }

    public static Stream<string> Lines(DirectoryInfo dic, Encoding encoding)
    {
        throw new NotImplementedException();
    }

    public static string ReadString(DirectoryInfo sug)
    {
        throw new NotImplementedException();
    }

    public static void CreateLink(FileSystemInfo lnk, FileSystemInfo target)
    {
        if(lnk is DirectoryInfo)
        {
            File.CreateSymbolicLink(lnk.FullName, target.FullName);
        }
        else
        {
            Directory.CreateSymbolicLink(lnk.FullName, target.FullName);
        }
    }

    public static void CreateHardLink(FileSystemInfo link, FileSystemInfo existing)
    {
        var windows = OperatingSystem.IsWindows();
        if (windows ? CreateHardLinkW(link.FullName, existing.FullName, IntPtr.Zero) : UnixLink(existing.FullName, link.FullName) == 0)
            return;

        var error = System.Runtime.InteropServices.Marshal.GetLastPInvokeError();
        var message = $"Cannot link {link.FullName} to {existing.FullName}: {System.Runtime.InteropServices.Marshal.GetPInvokeErrorMessage(error)}";
        if (error == 2)
            throw new FileNotFoundException(message);
        if (windows && error == 3)
            throw new DirectoryNotFoundException(message);
        if (error == (windows ? 183 : 17))
            throw new FileAlreadyExistsException(message);
        throw new IOException(message);
    }

    [System.Runtime.InteropServices.DllImport("kernel32", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateHardLinkW(string fileName, string existingFileName, IntPtr securityAttributes);

    [System.Runtime.InteropServices.DllImport("libc", EntryPoint = "link", SetLastError = true)]
    private static extern int UnixLink([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPUTF8Str)] string existing, [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPUTF8Str)] string link);

    public static FileStore GetFileStore(FileSystemInfo fileSystemInfo)
    {
        throw new NotImplementedException();
    }
}
