using System.Runtime.ExceptionServices;
using System.Text;

namespace Lucene.Util;

/// <summary>
/// Utilities for dealing with <see cref="IDisposable"/>s.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class IOUtils
{
    /// <summary>
    /// <para>
    /// UTF-8 charset string.
    /// </para>
    /// <para>
    /// Where possible, use <c>StandardCharsets.UTF_8</c> instead, as using the String constant may
    /// slow things down.
    /// </para>
    /// </summary>
    /// <remarks>See <c>StandardCharsets.UTF_8</c></remarks>
    public static readonly string UTF_8 = StandardCharsets.UTF_8.Name();
    // no instance
    private IOUtils()
    {
    }

    /// <summary>
    /// Closes all given <c>Closeable</c>s. Some of the <c>Closeable</c>s may be null; they
    /// are ignored. After everything is closed, the method either throws the first exception it hit
    /// while closing, or completes normally if there were no exceptions.
    /// </summary>
    /// <param name="objects">objects to call <c>close()</c> on</param>
    public static void Dispose(params IDisposable[] objects)
    {
        Dispose(Arrays.AsList(objects));
    }

    /// <summary>
    /// Closes all given <c>Closeable</c>s.
    /// </summary>
    /// <seealso cref="Dispose(IDisposable[])"/>
    public static void Dispose(IEnumerable<IDisposable> objects)
    {
        Exception th = null;
        foreach (IDisposable @object in objects)
        {
            try
            {
                if (@object != null)
                {
                    @object.Dispose();
                }
            }
            catch (Exception t)
            {
                th = UseOrSuppress(th, t);
            }
        }

        if (th != null)
        {
            throw RethrowAlways(th);
        }
    }

    /// <summary>
    /// Closes all given <c>Closeable</c>s, suppressing all thrown Throwables in <c>ex</c>. Some
    /// of the <c>Closeable</c>s may be null, they are ignored.
    /// </summary>
    /// <param name="objects">objects to call <c>close()</c> on</param>
    public static void CloseWhileSuppressingExceptions(Exception ex, params IDisposable[] objects)
    {
        CloseWhileSuppressingExceptions(ex, Arrays.AsList(objects));
    }

    /// <summary>
    /// Closes all given <c>Closeable</c>s, suppressing all thrown Throwables in <c>ex</c>. Even
    /// if a <see cref="Exception"/> is thrown all given closeable are closed.
    /// </summary>
    /// <seealso cref="CloseWhileHandlingException(IDisposable[])"/>
    public static void CloseWhileSuppressingExceptions(Exception ex, IEnumerable<IDisposable> objects)
    {
        Exception firstError = ex.IsBad() ? ex : null;
        foreach (IDisposable @object in objects)
        {
            try
            {
                if (@object != null)
                {
                    @object.Dispose();
                }
            }
            catch (Exception e)
            {
                if (firstError == null && e.IsBad())
                {
                    // don't try and suppress it - this Error should be the thing that is thrown
                    firstError = e;
                    firstError.AddSuppressed(ex);
                }
                else
                {
                    ex.AddSuppressed(e);
                }
            }
        }

        if (firstError != null)
        {
            ExceptionDispatchInfo.Throw(firstError);
        }
    }

    /// <summary>
    /// Closes all given <c>Closeable</c>s, ignoring all thrown exceptions. Some of the <c>Closeable</c>s may be null, they are ignored.
    /// </summary>
    /// <param name="objects">objects to call <c>close()</c> on</param>
    public static void CloseWhileHandlingException(params IDisposable[] objects)
    {
        CloseWhileHandlingException(Arrays.AsList(objects));
    }

    /// <summary>
    /// Closes all given <c>Closeable</c>s, ignoring all thrown non <see cref="Exception"/> exceptions.
    /// Even if a <see cref="Exception"/> is thrown all given closeable are closed.
    /// </summary>
    /// <seealso cref="CloseWhileHandlingException(IDisposable[])"/>
    public static void CloseWhileHandlingException(IEnumerable<IDisposable> objects)
    {
        Exception firstError = null;
        Exception firstThrowable = null;
        foreach (IDisposable @object in objects)
        {
            try
            {
                if (@object != null)
                {
                    @object.Dispose();
                }
            }
            // Java's AssertionError is an Error; an assertion is a plain InvalidOperationException here.
            catch (Exception e) when (e.IsBad() || e is NotImplementedException || e.GetType() == typeof(InvalidOperationException))
            {
                firstError = UseOrSuppress(firstError, e);
            }
            catch (Exception t)
            {
                firstThrowable = UseOrSuppress(firstThrowable, t);
            }
        }

        if (firstError != null)
        {
            // we ensure that we bubble up any errors. We can't recover from these but need to make sure
            // they are
            //// bubbled up. if a non-Error is thrown we also add the suppressed exceptions to it.
            if (firstThrowable != null)
            {
                firstError.AddSuppressed(firstThrowable);
            }

            ExceptionDispatchInfo.Throw(firstError);
        }
    }

    /// <summary>
    /// <para>
    /// Wrapping the given <see cref="Stream"/> in a reader using a <c>CharsetDecoder</c>. Unlike
    /// Java's defaults this reader will throw an exception if your it detects the read charset doesn't
    /// match the expected <see cref="Charset"/>.
    /// </para>
    /// <para>
    /// Decoding readers are useful to load configuration files, stopword lists or synonym files to
    /// detect character set problems. However, it's not recommended to use as a common purpose reader.
    /// </para>
    /// </summary>
    /// <param name="stream">the stream to wrap in a reader</param>
    /// <param name="charSet">the expected charset</param>
    /// <returns>a wrapping reader</returns>
    public static StreamReader GetDecodingReader(Stream stream, Encoding charSet)
    {
        var resEncoding = Encoding.GetEncoding(charSet.CodePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
        //CharsetDecoder charSetDecoder = charSet.NewDecoder().OnMalformedInput(CodingErrorAction.REPORT).OnUnmappableCharacter(CodingErrorAction.REPORT);
        return new StreamReader(stream, resEncoding);
    }

    /// <summary>
    /// Wrap all calls to <c>Class.GetResource(string)</c> or <c>Class.GetResourceAsStream(string)</c> using this method to enforce existence of the resource. This
    /// code works around those methods returning <c>null</c> to signal non-existence.
    /// </summary>
    /// <param name="resource">return value of above methods</param>
    /// <param name="name">of resource</param>
    /// <returns>the resource passed in if existent</returns>
    /// <exception cref="FileNotFoundException">if resource was not found</exception>
    public static T RequireResourceNonNull<T>(T resource, string name)
    {
        if (resource == null)
        {
            throw new FileNotFoundException("The resource '" + name + "' was not found.");
        }

        return resource;
    }

    /// <summary>
    /// <para>
    /// Deletes all given files, ignoring all thrown Throwables.
    /// </para>
    /// <para>
    /// Note that the files should not be null.
    /// </para>
    /// </summary>
    public static void DeleteFilesIgnoringExceptions(Directory dir, ICollection<string> files)
    {
        foreach (string name in files)
        {
            try
            {
                dir.DeleteFile(name);
            }
            catch (Exception)
            {
            }
        }
    }

    /// <summary>
    /// <para>
    /// Deletes all given files, ignoring all thrown Throwables.
    /// </para>
    /// <para>
    /// Note that the files should not be null.
    /// </para>
    /// </summary>
    public static void DeleteFilesIgnoringExceptions(Directory dir, params string[] files)
    {
        DeleteFilesIgnoringExceptions(dir, Arrays.AsList(files));
    }

    /// <summary>
    /// <para>
    /// Deletes all given files, suppressing all thrown Throwables in <c>ex</c>.
    /// </para>
    /// <para>
    /// Note that the files should not be null.
    /// </para>
    /// </summary>
    public static void DeleteFilesSuppressingExceptions(Exception ex, Directory dir, ICollection<string> files)
    {
        Exception firstError = ex.IsBad() ? ex : null;
        foreach (string name in files)
        {
            try
            {
                dir.DeleteFile(name);
            }
            catch (Exception d)
            {
                if (firstError == null && d.IsBad())
                {
                    // don't try and suppress it - this Error should be the thing that is thrown
                    firstError = d;
                    firstError.AddSuppressed(ex);
                }
                else
                {
                    ex.AddSuppressed(d);
                }
            }
        }

        if (firstError != null)
        {
            ExceptionDispatchInfo.Throw(firstError);
        }
    }

    /// <summary>
    /// <para>
    /// Deletes all given files, suppressing all thrown Throwables in <c>ex</c>.
    /// </para>
    /// <para>
    /// Note that the files should not be null.
    /// </para>
    /// </summary>
    public static void DeleteFilesSuppressingExceptions(Exception ex, Directory dir, params string[] files)
    {
        DeleteFilesSuppressingExceptions(ex, dir, Arrays.AsList(files));
    }

    /// <summary>
    /// Deletes all given file names. Some of the file names may be null; they are ignored. After
    /// everything is deleted, the method either throws the first exception it hit while deleting, or
    /// completes normally if there were no exceptions.
    /// </summary>
    /// <param name = "dir">Directory to delete files from</param>
    /// <param name = "names">file names to delete</param>
    public static void DeleteFiles(Directory dir, IEnumerable<string> names)
    {
        Exception th = null;
        foreach (string name in names)
        {
            if (name != null)
            {
                try
                {
                    dir.DeleteFile(name);
                }
                catch (Exception t)
                {
                    th = UseOrSuppress(th, t);
                }
            }
        }

        if (th != null)
        {
            throw RethrowAlways(th);
        }
    }

    /// <summary>
    /// <para>
    /// Deletes all given files, ignoring all thrown Throwables.
    /// </para>
    /// <para>
    /// Some of the files may be null, if so they are ignored.
    /// </para>
    /// </summary>
    public static void DeleteFilesIgnoringExceptions(params FileSystemInfo[] files)
    {
        DeleteFilesIgnoringExceptions(Arrays.AsList(files));
    }

    /// <summary>
    /// <para>
    /// Deletes all given files, ignoring all thrown Throwables.
    /// </para>
    /// <para>
    /// Some of the files may be null, if so they are ignored.
    /// </para>
    /// </summary>
    public static void DeleteFilesIgnoringExceptions(ICollection<FileSystemInfo> files)
    {
        foreach (FileSystemInfo name in files)
        {
            if (name != null)
            {
                try
                {
                    Files.Delete(name);
                }
                catch (Exception)
                {
                }
            }
        }
    }

    /// <summary>
    /// <para>
    /// Deletes all given files, suppressing all thrown Throwables in <c>ex</c>.
    /// </para>
    /// <para>
    /// Some of the files may be null, if so they are ignored.
    /// </para>
    /// </summary>
    public static void DeleteFilesSuppressingExceptions(Exception ex, params DirectoryInfo[] files)
    {
        DeleteFilesSuppressingExceptions(ex, Arrays.AsList(files));
    }

    /// <summary>
    /// <para>
    /// Deletes all given files, suppressing all thrown Throwables in <c>ex</c>.
    /// </para>
    /// <para>
    /// Some of the files may be null, if so they are ignored.
    /// </para>
    /// </summary>
    public static void DeleteFilesSuppressingExceptions(Exception ex, ICollection<DirectoryInfo> files)
    {
        foreach (DirectoryInfo name in files)
        {
            if (name != null)
            {
                try
                {
                    Files.Delete(name);
                }
                catch (Exception d)
                {
                    ex.AddSuppressed(d);
                }
            }
        }
    }

    /// <summary>
    /// Deletes all given <c>Path</c>s, if they exist. Some of the <c>File</c>s may be
    /// null; they are ignored. After everything is deleted, the method either throws the first
    /// exception it hit while deleting, or completes normally if there were no exceptions.
    /// </summary>
    /// <param name="files">files to delete</param>
    public static void DeleteFilesIfExist(params FileSystemInfo[] files)
    {
        DeleteFilesIfExist(Arrays.AsList(files));
    }

    /// <summary>
    /// Deletes all given <c>Path</c>s, if they exist. Some of the <c>File</c>s may be
    /// null; they are ignored. After everything is deleted, the method either throws the first
    /// exception it hit while deleting, or completes normally if there were no exceptions.
    /// </summary>
    /// <param name="files">files to delete</param>
    public static void DeleteFilesIfExist(ICollection<FileSystemInfo> files)
    {
        Exception th = null;
        foreach (FileSystemInfo file in files)
        {
            try
            {
                if (file != null)
                {
                    Files.DeleteIfExists(file);
                }
            }
            catch (Exception t)
            {
                th = UseOrSuppress(th, t);
            }
        }

        if (th != null)
        {
            throw RethrowAlways(th);
        }
    }

    /// <summary>
    /// Deletes one or more files or directories (and everything underneath it).
    /// </summary>
    /// <exception cref = "IOException">if any of the given files (or their subhierarchy files in case of
    ///     directories) cannot be removed.</exception>
    public static void Rm(params FileSystemInfo[] locations)
    {
        LinkedHashMap<FileSystemInfo, Exception> unremoved = Rm(new LinkedHashMap<FileSystemInfo, Exception>(), locations);
        if (!unremoved.IsEmpty())
        {
            StringBuilder b = new StringBuilder("Could not remove the following files (in the order of attempts):\n");
            foreach (KeyValuePair<FileSystemInfo, Exception> kv in unremoved.EntrySet())
            {
                b.Append("   ").Append(kv.GetKey().ToAbsolutePath()).Append(": ").Append(kv.GetValue()).Append("\n");
            }

            throw new IOException(b.ToString());
        }
    }

    private static LinkedHashMap<FileSystemInfo, Exception> Rm(LinkedHashMap<FileSystemInfo, Exception> unremoved, params FileSystemInfo[] locations)
    {
        if (locations != null)
        {
            foreach (FileSystemInfo location in locations)
            {
                // TODO: remove this leniency!
                if (location != null && Files.Exists(location))
                {
                    try
                    {
                        Files.WalkFileTree(location, new AnonymousFileVisitor(unremoved));
                    }
                    catch (IOException impossible)
                    {
                        throw new InvalidOperationException("visitor threw exception", impossible);
                    }
                }
            }
        }

        return unremoved;
    }

    private sealed class AnonymousFileVisitor : FileVisitor<FileSystemInfo>
    {
        private LinkedHashMap<FileSystemInfo, Exception> unremoved;

        public AnonymousFileVisitor(LinkedHashMap<FileSystemInfo, Exception> unremoved)
        {
            this.unremoved = unremoved;
        }

        public override FileVisitResult PreVisitDirectory(FileSystemInfo dir, BasicFileAttributes attrs)
        {
            return FileVisitResult.CONTINUE;
        }

        public override FileVisitResult PostVisitDirectory(FileSystemInfo dir, IOException impossible)
        {
            if (Asserts.Enabled && !(impossible == null))
                throw new InvalidOperationException("impossible==null");
            try
            {
                Files.Delete(dir);
            }
            catch (IOException e)
            {
                unremoved.Put(dir, e);
            }

            return FileVisitResult.CONTINUE;
        }

        public override FileVisitResult VisitFile(FileSystemInfo file, BasicFileAttributes attrs)
        {
            try
            {
                Files.Delete(file);
            }
            catch (IOException exc)
            {
                unremoved.Put(file, exc);
            }

            return FileVisitResult.CONTINUE;
        }

        public override FileVisitResult VisitFileFailed(FileSystemInfo file, IOException exc)
        {
            if (exc != null)
            {
                unremoved.Put(file, exc);
            }

            return FileVisitResult.CONTINUE;
        }
    }

    /// <summary>
    /// <para>
    /// This utility method takes a previously caught (non-null) <c>Throwable</c> and rethrows either
    /// the original argument if it was a subclass of the <c>IOException</c> or an <c>RuntimeException</c> with the cause set to the argument.
    /// </para>
    /// <para>
    /// This method <b>never returns any value</b>, even though it declares a return value
    /// of type <see cref="Exception"/>. The return value declaration is very useful to let the compiler know
    /// that the code path following the invocation of this method is unreachable. So in most cases the
    /// invocation of this method will be guarded by an <c>if</c> and used together with a <c>throw</c> statement, as in:
    /// </para>
    /// <code>
    /// if (t != null) throw IOUtils.rethrowAlways(t)
    /// </code>
    /// </summary>
    /// <param name="th">The throwable to rethrow, <b>must not be null</b>.</param>
    /// <returns>This method always results in an exception, it never returns any value. See method
    ///     documentation for details and usage example.</returns>
    /// <exception cref="IOException">if the argument was an instance of IOException</exception>
    /// <exception cref="Exception">with the <c>Exception.GetCause()</c> set to the argument, if
    ///     it was not an instance of IOException.</exception>
    public static Exception RethrowAlways(Exception th)
    {
        if (th == null)
        {
            throw new InvalidOperationException("rethrow argument must not be null.");
        }

        // Java wraps the checked exceptions it does not declare. There are none here.
        ExceptionDispatchInfo.Throw(th);
        return th;
    }

    /// <summary>
    /// Ensure that any writes to the given file is written to the storage device that contains it.
    /// </summary>
    /// <param name = "fileToSync">the file to fsync</param>
    /// <param name = "isDir">if true, the given file is a directory (we open for read and ignore IOExceptions,
    ///     because not all file systems and operating systems allow to fsync on a directory)</param>
    public static void Fsync(FileSystemInfo fileToSync, bool isDir)
    {
        // If the file is a directory we have to open read-only, for regular files we must open r/w for
        // the fsync to have an effect.
        // See http://blog.httrack.com/blog/2013/11/15/everything-you-always-wanted-to-know-about-fsync/
        if (isDir && Constants.WINDOWS)
        {
            // opening a directory on Windows fails, directories can not be fsynced there
            if (Files.Exists(fileToSync) == false)
            {
                // yet do not suppress trying to fsync directories that do not exist
                throw new FileNotFoundException(fileToSync.ToString());
            }

            return;
        }

        using (FileChannel file = FileChannel.Open(fileToSync, isDir ? OpenOption.READ : OpenOption.WRITE))
        {
            try
            {
                file.Force(true);
            }
            catch (IOException e)
            {
                if (isDir)
                {
                    if (Asserts.Enabled && !((Constants.LINUX || Constants.MAC_OS_X) == false))
                        throw new InvalidOperationException("On Linux and MacOSX fsyncing a directory should not throw IOException, " + "we just don't want to rely on that in production (undocumented). Got: " + e);
                    // Ignore exception if it is a directory
                    return;
                }

                // Throw original exception
                throw;
            }
        }
    }

    /// <summary>
    /// Returns the second throwable if the first is null otherwise adds the second as suppressed to
    /// the first and returns it.
    /// </summary>
    public static T UseOrSuppress<T>(T first, T second)
        where T : Exception
    {
        if (first == null)
        {
            return second;
        }
        else
        {
            first.AddSuppressed(second);
        }

        return first;
    }

    /// <summary>
    /// Applies the consumer to all non-null elements in the collection even if an exception is thrown.
    /// The first exception thrown by the consumer is re-thrown and subsequent exceptions are
    /// suppressed.
    /// </summary>
    public static void ApplyToAll<T>(IEnumerable<T> collection, IOConsumer<T> consumer)
    {
        IOUtils.Dispose(collection.Stream().Filter(Objects.NonNull).Map((t) => (IDisposable)WrapperUtils.Create(() => consumer(t))).ToArray());
    }
}
