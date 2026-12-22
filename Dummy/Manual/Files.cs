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
        if (source is DummyFileSystemInfo dfi)
        {
            dfi.GetFileSystem().Provider().Copy(source, target, Array.Empty<CopyOption>());
            return;
        }
        if (target is DummyFileSystemInfo dfiTarget)
        {
            dfiTarget.GetFileSystem().Provider().Copy(source, target, Array.Empty<CopyOption>());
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
        if (f is DummyFileSystemInfo dfi)
        {
            dfi.GetFileSystem().Provider().CreateDirectory(f, Array.Empty<FileAttribute<object>>());
            return;
        }
        if (f.Exists)
            throw new System.IO.IOException("Directory already exists " + f.FullName);

		if (f is DirectoryInfo di)
            di.Create();
        else
            new DirectoryInfo(f.ToAbsolutePath().ToString()).Create();
    }

    public static FileSystemInfo CreateFile(FileSystemInfo lockFile)
    {
        if (lockFile is DummyFileSystemInfo dfi)
        {
            dfi.GetFileSystem().Provider().NewOutputStream(lockFile, OpenOption.CREATE_NEW, OpenOption.WRITE).Dispose();
            return lockFile;
        }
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
    public static FileSystemInfo CreateTempFile(FileSystemInfo dir, object? prefix, object? suffix)
    {
        string p = prefix?.ToString() ?? "tmp";
        string s = suffix?.ToString() ?? ".tmp";
        for (int i = 0; i < 10000; i++)
        {
            FileSystemInfo candidate = dir.Resolve($"{p}{Guid.NewGuid():N}{s}");
            try
            {
                using (NewOutputStream(candidate, OpenOption.CREATE_NEW, OpenOption.WRITE))
                {
                }
                return candidate;
            }
            catch (FileAlreadyExistsException)
            {
            }
        }
        throw new IOException($"Unable to create temporary file in {dir.FullName}");
    }

    public static void Delete(FileSystemInfo file)
    {
        if (file is DummyFileSystemInfo dfi)
        {
            dfi.GetFileSystem().Provider().Delete(file);
            return;
        }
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
        if (file is DummyFileSystemInfo dfi)
        {
            dfi.GetFileSystem().Provider().DeleteIfExists(file);
            return;
        }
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
        return File.Exists(directoryInfo.FullName);
    }

    public static void Move(FileSystemInfo v1, FileSystemInfo v2, object aTOMIC_MOVE)
    {
        if (v1 is DummyFileSystemInfo dfi)
        {
            CopyOption[] opts = aTOMIC_MOVE switch
            {
                CopyOption co => [co],
                StandardCopyOption sco => [new StandardCopyOptionWrapper(sco)],
                _ => Array.Empty<CopyOption>()
            };
            dfi.GetFileSystem().Provider().Move(v1, v2, opts);
            return;
        }
        bool overwrite = Equals(aTOMIC_MOVE, StandardCopyOption.REPLACE_EXISTING);
        File.Move(v1.FullName, v2.FullName, overwrite);
    }

    internal sealed class StandardCopyOptionWrapper : CopyOption
    {
        public StandardCopyOption Option { get; }
        public StandardCopyOptionWrapper(StandardCopyOption option) => Option = option;
    }

    public static void Move(FileSystemInfo file, FileSystemInfo target)
    {
        if (file is DummyFileSystemInfo dfi)
        {
            dfi.GetFileSystem().Provider().Move(file, target, Array.Empty<CopyOption>());
            return;
        }
        File.Move(file.FullName, target.FullName, overwrite: false);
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
        return new StreamWriter(new BufferedStream(NewOutputStream(directoryInfo)), uTF_8);
    }

    public static SeekableByteChannel NewByteChannel(FileSystemInfo file, params OpenOption[] options)
    {
        if (file is DummyFileSystemInfo dfi)
        {
            return dfi.GetFileSystem().Provider().NewByteChannel(file, new HashSet<OpenOption>(options), Array.Empty<FileAttribute<object>>());
        }
        FileMode mode = options.Length == 0 ? FileMode.Open : ToMode(options);
        FileAccess access = options.Length == 0 ? FileAccess.Read : ToAccess(options);
        try
        {
            return new FileStreamSeekableByteChannel(new FileStream(file.FullName, mode, access, FileShare.ReadWrite));
        }
        catch (IOException ioe) when (IsAlreadyExists(ioe))
        {
            throw new FileAlreadyExistsException($"File already exists {file.FullName}", ioe) { HResult = ioe.HResult };
        }
    }

    public static DirectoryStream<FileSystemInfo> NewDirectoryStream(FileSystemInfo dir)
    {
        if (dir is DummyFileSystemInfo dfi)
        {
            return dfi.GetFileSystem().Provider().NewDirectoryStream(dir, AcceptAllFilter.Instance);
        }
        return NewDirectoryStream(dir, "*");
    }

    private sealed class AcceptAllFilter : Filter<FileSystemInfo>
    {
        public static readonly AcceptAllFilter Instance = new();
        public override bool Accept(FileSystemInfo entry) => true;
    }

    public static DirectoryStream<FileSystemInfo> NewDirectoryStream(FileSystemInfo dir, string v)
    {
        if (dir is DummyFileSystemInfo dfi)
        {
            return dfi.GetFileSystem().Provider().NewDirectoryStream(dir, new GlobFilter(v));
        }
        var entries = new DirectoryInfo(dir.ToUri().LocalPath).GetFileSystemInfos(v)
            .Select(e => (FileSystemInfo)e)
            .ToList();
        return new DirectoryStream<FileSystemInfo>(entries);
    }

    private sealed class GlobFilter : Filter<FileSystemInfo>
    {
        private readonly string glob;
        public GlobFilter(string glob) => this.glob = glob;
        public override bool Accept(FileSystemInfo entry)
        {
            return System.IO.Enumeration.FileSystemName.MatchesSimpleExpression(glob, entry.GetFileName().ToString());
        }
    }

    public static Stream NewInputStream(FileSystemInfo path, params OpenOption[] options)
    {
        if (path is DummyFileSystemInfo dfi)
            return dfi.GetFileSystem().Provider().NewInputStream(path, options);
        if (options.Length == 0)
            return new FileStream(path.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 0);

        return new FileStream(path.FullName, ToMode(options), ToAccess(options), FileShare.ReadWrite, 0);
    }
    public static Stream NewOutputStream(FileSystemInfo directoryInfo, params OpenOption[] options)
    {
        if (directoryInfo is DummyFileSystemInfo dfi)
            return dfi.GetFileSystem().Provider().NewOutputStream(directoryInfo, options);
        try
        {
            if (options.Length == 0)
                return NewOutputStream(directoryInfo);
            return File.Open(directoryInfo.FullName, ToMode(options), ToAccess(options), FileShare.Read);
        } 
        catch(IOException ioe) when (IsAlreadyExists(ioe))
        {
            throw new FileAlreadyExistsException($"File already exists {directoryInfo.FullName}", ioe)
            {
                HResult = ioe.HResult
            };
        }
    }

    internal static bool IsAlreadyExists(IOException ioe)
    {
        return OperatingSystem.IsWindows() ? ioe.HResult == unchecked((int)0x80070050) : ioe.HResult == 17;
    }

    internal static FileAccess ToAccess(OpenOption[] options)
    {
        bool read = options.Contains(OpenOption.READ);
        bool write = options.Contains(OpenOption.WRITE)
            || options.Contains(OpenOption.APPEND)
            || options.Contains(OpenOption.CREATE_NEW)
            || options.Contains(OpenOption.CREATE);
        if (read && write)
            return FileAccess.ReadWrite;
        if (write)
            return FileAccess.Write;
        return FileAccess.Read;
    }

    internal static FileMode ToMode(OpenOption[] options)
    {
        if (options.Contains(OpenOption.CREATE_NEW))
            return FileMode.CreateNew;
        // Java's CREATE opens an existing file as is; truncating is TRUNCATE_EXISTING's job. A
        // truncated write.lock changes its ctime, which Linux .NET reports as the creation time
        // NativeFSLock checks.
        if (options.Contains(OpenOption.CREATE))
            return FileMode.OpenOrCreate;
        if (options.Contains(OpenOption.APPEND))
            return FileMode.Append;
        return FileMode.Open;
    }

    public static Stream NewOutputStream(FileSystemInfo path)
    {
        if (path is DummyFileSystemInfo dfi)
            return dfi.GetFileSystem().Provider().NewOutputStream(path);
        return File.Open(path.FullName, FileMode.Create, FileAccess.Write, FileShare.Read);
    }

    public static byte[] ReadAllBytes(FileSystemInfo output)
    {
        using var input = NewInputStream(output);
        using var ms = new MemoryStream();
        input.CopyTo(ms);
        return ms.ToArray();
    }

    public static IList<string> ReadAllLines(FileSystemInfo forkArgsPath, Charset charset)
    {
        var lines = new List<string>();
        using var reader = NewBufferedReader(forkArgsPath, charset.Encoding);
        string? line;
        while ((line = reader.ReadLine()) != null)
            lines.Add(line);
        return lines;
    }
    public static IList<string> ReadAllLines(FileSystemInfo forkArgsPath)
    {
        var lines = new List<string>();
        using var reader = NewBufferedReader(forkArgsPath, Encoding.UTF8);
        string? line;
        while ((line = reader.ReadLine()) != null)
            lines.Add(line);
        return lines;
    }


    public static BasicFileAttributes ReadAttributes(FileSystemInfo realPath, Type type)
    {
        if (realPath is DummyFileSystemInfo dfi)
            return dfi.GetFileSystem().Provider().ReadAttributes<BasicFileAttributes>(realPath, type, Array.Empty<LinkOption>());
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
        return Exists(dataPath);
    }

    public static Stream<string> Lines(DirectoryInfo dic, Encoding encoding)
    {
        return new Stream<string>(new DisposableLineSequence(NewBufferedReader(dic, encoding)));
    }

    private sealed class DisposableLineSequence : IEnumerable<string>, IDisposable
    {
        private readonly StreamReader reader;
        public DisposableLineSequence(StreamReader reader) => this.reader = reader;
        public IEnumerator<string> GetEnumerator()
        {
            using (reader)
            {
                string? line;
                while ((line = reader.ReadLine()) != null)
                    yield return line;
            }
        }
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
        public void Dispose() => reader.Dispose();
    }

    public static string ReadString(DirectoryInfo sug)
    {
        using var reader = NewBufferedReader(sug, Encoding.UTF8);
        return reader.ReadToEnd();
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
