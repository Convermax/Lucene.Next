using System.Text;

namespace Lucene.Support;

public static class Files
{
    internal static FileSystemProvider Provider(FileSystemInfo path)
    {
        return path is VirtualFileSystemInfo dfi ? dfi.GetFileSystem().Provider() : FileSystemProvider.Default;
    }

    // .NET reports some failures with types that code translated from Java does not catch: a refused
    // access is not an IOException there, a missing folder is not a FileNotFoundException.
    internal static T WithJavaErrors<T>(FileSystemInfo path, Func<T> operation)
    {
        try
        {
            return operation();
        }
        catch (UnauthorizedAccessException e)
        {
            throw new AccessDeniedException(path.FullName, e);
        }
        catch (DirectoryNotFoundException e)
        {
            throw new FileNotFoundException(e.Message, path.FullName, e);
        }
        catch (IOException e) when (IsAlreadyExists(e))
        {
            throw new FileAlreadyExistsException($"File already exists {path.FullName}", e) { HResult = e.HResult };
        }
    }

    internal static void WithJavaErrors(FileSystemInfo path, Action operation)
    {
        WithJavaErrors(path, () =>
        {
            operation();
            return true;
        });
    }

    // The JDK lets others delete a file it has open, on Windows too.
    internal static FileStream OpenStream(FileSystemInfo path, FileMode mode, FileAccess access, FileShare share, int bufferSize = 4096, bool useAsync = false, FileOptions options = FileOptions.None)
    {
        if (useAsync)
            options |= FileOptions.Asynchronous;
        return WithJavaErrors(path, () => new FileStream(path.FullName, mode, access, share | FileShare.Delete, bufferSize, options));
    }

    internal static FileStream OpenStream(FileSystemInfo path, OpenOption[] options, FileShare share, int bufferSize = 4096, bool useAsync = false)
    {
        FileOptions fileOptions = options.Contains(OpenOption.DELETE_ON_CLOSE) ? FileOptions.DeleteOnClose : FileOptions.None;
        bool appendOnly = options.Contains(OpenOption.APPEND) && !options.Contains(OpenOption.CREATE) && !options.Contains(OpenOption.CREATE_NEW);
        if (appendOnly)
        {
            var fs = OpenStream(path, FileMode.Open, ToAccess(options), share, bufferSize, useAsync, fileOptions);
            fs.Seek(0, SeekOrigin.End);
            return fs;
        }
        return OpenStream(path, ToMode(options), ToAccess(options), share, bufferSize, useAsync, fileOptions);
    }

    public static void Copy(FileSystemInfo source, FileSystemInfo target)
    {
        var provider = Provider(source is VirtualFileSystemInfo ? source : target);
        provider.Copy(source, target, Array.Empty<CopyOption>());
    }

    public static void CreateDirectories(FileSystemInfo path)
    {
        string full = path is DirectoryInfo di ? di.FullName : path.ToAbsolutePath().ToString();
        if (File.Exists(full))
            throw new FileAlreadyExistsException($"File already exists {full}");
        if (Directory.Exists(full))
            return;
        WithJavaErrors(path, () => Directory.CreateDirectory(full));
    }

    public static void CreateDirectory(FileSystemInfo f)
    {
        Provider(f).CreateDirectory(f, Array.Empty<FileAttribute<object>>());
    }

    public static FileSystemInfo CreateFile(FileSystemInfo lockFile)
    {
        NewByteChannel(lockFile, OpenOption.CREATE_NEW, OpenOption.WRITE).Dispose();
        return lockFile;
    }

    public static FileSystemInfo CreateTempDirectory(string path)
    {
        return Directory.CreateTempSubdirectory(path);
    }

    public static DirectoryInfo CreateTempDirectory(DirectoryInfo di, string prefix)
    {
        string baseDir = di.ToAbsolutePath().ToString();
        if (!Directory.Exists(baseDir))
            throw new FileNotFoundException(baseDir);
        for (int i = 0; i < 10000; i++)
        {
            string candidate = Path.Combine(baseDir, $"{prefix}{Guid.NewGuid():N}");
            if (!Directory.Exists(candidate) && !File.Exists(candidate))
            {
                return Directory.CreateDirectory(candidate);
            }
        }
        throw new IOException($"Unable to create temporary directory in {baseDir}");
    }

    public static FileSystemInfo CreateTempFile(FileSystemInfo dir, object? prefix, object? suffix)
    {
        string p = prefix?.ToString() ?? "";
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
        Provider(file).Delete(file);
    }

    public static void DeleteIfExists(FileSystemInfo file)
    {
        Provider(file).DeleteIfExists(file);
    }

    public static bool Exists(FileSystemInfo location)
    {
        return File.Exists(location.FullName) || Directory.Exists(location.FullName);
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
        CopyOption[] opts = aTOMIC_MOVE switch
        {
            CopyOption co => [co],
            StandardCopyOption sco => [new StandardCopyOptionWrapper(sco)],
            _ => Array.Empty<CopyOption>()
        };
        Provider(v1).Move(v1, v2, opts);
    }

    internal sealed class StandardCopyOptionWrapper : CopyOption
    {
        public StandardCopyOption Option { get; }
        public StandardCopyOptionWrapper(StandardCopyOption option) => Option = option;
    }

    public static void Move(FileSystemInfo file, FileSystemInfo target)
    {
        Provider(file).Move(file, target, Array.Empty<CopyOption>());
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
        var encoding = uTF_8 is UTF8Encoding ? new UTF8Encoding(false, true) : Encoding.GetEncoding(uTF_8.CodePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
        return new StreamWriter(new BufferedStream(NewOutputStream(directoryInfo)), encoding);
    }

    public static SeekableByteChannel NewByteChannel(FileSystemInfo file, params OpenOption[] options)
    {
        return Provider(file).NewByteChannel(file, new HashSet<OpenOption>(options), Array.Empty<FileAttribute<object>>());
    }

    public static DirectoryStream<FileSystemInfo> NewDirectoryStream(FileSystemInfo dir)
    {
        return Provider(dir).NewDirectoryStream(dir, AcceptAllFilter.Instance);
    }

    private sealed class AcceptAllFilter : Filter<FileSystemInfo>
    {
        public static readonly AcceptAllFilter Instance = new();
        public override bool Accept(FileSystemInfo entry) => true;
    }

    public static DirectoryStream<FileSystemInfo> NewDirectoryStream(FileSystemInfo dir, string v)
    {
        return Provider(dir).NewDirectoryStream(dir, new GlobFilter(v));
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
        foreach (var opt in options)
        {
            if (opt is OpenOption.WRITE or OpenOption.APPEND or OpenOption.CREATE or OpenOption.CREATE_NEW)
                throw new NotSupportedException($"{opt} not allowed");
        }
        return Provider(path).NewInputStream(path, options);
    }

    public static Stream NewOutputStream(FileSystemInfo directoryInfo, params OpenOption[] options)
    {
        if (options.Contains(OpenOption.READ))
            throw new ArgumentException("READ not allowed");
        return Provider(directoryInfo).NewOutputStream(directoryInfo, options);
    }

    internal static bool IsAlreadyExists(IOException ioe)
    {
        return OperatingSystem.IsWindows() ? ioe.HResult is unchecked((int)0x80070050) or unchecked((int)0x800700B7) : ioe.HResult == 17;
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
        return Provider(path).NewOutputStream(path);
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
        return Provider(realPath).ReadAttributes<BasicFileAttributes>(realPath, type, Array.Empty<LinkOption>());
    }

    public static long Size(FileSystemInfo value)
    {
        var fi = new FileInfo(value.FullName);
        if (fi.ResolveLinkTarget(returnFinalTarget: true) is FileInfo target)
            return target.Length;
        return fi.Length;
    }

    public static void WalkFileTree<T>(FileSystemInfo location, FileVisitor<T> visitor)
    {
        BasicFileAttributes attrs;
        try
        {
            attrs = ReadAttributes(location, typeof(BasicFileAttributes));
        }
        catch (IOException e)
        {
            visitor.VisitFileFailed(location, e);
            return;
        }

        // Java does not follow links here, so deleting a tree removes a link and leaves its target alone.
        if (!IsDirectory(location) || new DirectoryInfo(location.FullName).LinkTarget != null)
        {
            visitor.VisitFile(location, attrs);
            return;
        }

        visitor.PreVisitDirectory(location, attrs);

        var entries = new List<FileSystemInfo>();
        try
        {
            using var stream = NewDirectoryStream(location);
            foreach (var entry in stream)
                entries.Add(entry);
        }
        catch (IOException e)
        {
            visitor.PostVisitDirectory(location, e);
            return;
        }

        foreach (var entry in entries)
            WalkFileTree<T>(entry, visitor);

        visitor.PostVisitDirectory(location, null);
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
        Provider(lnk).CreateLink(lnk, target);
    }

    public static void CreateHardLink(FileSystemInfo link, FileSystemInfo existing)
    {
        var windows = OperatingSystem.IsWindows();
        if (windows ? CreateHardLinkW(link.FullName, existing.FullName, IntPtr.Zero) : UnixLink(existing.FullName, link.FullName) == 0)
            return;

        var error = System.Runtime.InteropServices.Marshal.GetLastPInvokeError();
        var message = $"Cannot link {link.FullName} to {existing.FullName}: {System.Runtime.InteropServices.Marshal.GetPInvokeErrorMessage(error)}";
        if (error == 2 || (windows && error == 3))
            throw new FileNotFoundException(message);
        if (error == (windows ? 183 : 17))
            throw new FileAlreadyExistsException(message);
        throw new IOException(message);
    }

    [System.Runtime.InteropServices.DllImport("kernel32", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateHardLinkW(string fileName, string existingFileName, IntPtr securityAttributes);

    [System.Runtime.InteropServices.DllImport("libc", EntryPoint = "link", SetLastError = true)]
    private static extern int UnixLink([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPUTF8Str)] string existing, [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPUTF8Str)] string link);
}
