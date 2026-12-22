using Lucene.Store;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Runtime.ExceptionServices;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Util;
public sealed class IOUtils
{
    /// <summary>
    /// UTF-8 charset string.
    /// 
    /// <p>Where possible, use {@link StandardCharsets#UTF_8} instead, as using the String constant may
    /// slow things down.
    /// </summary>
    /// <remarks>@seeStandardCharsets#UTF_8</remarks>
    public static readonly string UTF_8 = StandardCharsets.UTF_8.Name();
    // no instance
    private IOUtils()
    {
    }

    /// <summary>
    /// Closes all given <code>Closeable</code>s. Some of the <code>Closeable</code>s may be null; they
    /// are ignored. After everything is closed, the method either throws the first exception it hit
    /// while closing, or completes normally if there were no exceptions.
    /// </summary>
    /// <param name = "objects">objects to call <code>close()</code> on</param>
    public static void Dispose(params IDisposable[] objects)
    {
        Dispose(DummyArrays.AsList(objects));
    }

    /// <summary>
    /// Closes all given <code>Closeable</code>s.
    /// </summary>
    /// <remarks>@see#close(Closeable...)</remarks>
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
    /// Closes all given <code>Closeable</code>s, suppressing all thrown Throwables in {@code ex}. Some
    /// of the <code>
    /// Closeable</code>s may be null, they are ignored.
    /// </summary>
    /// <param name = "objects">objects to call <code>close()</code> on</param>
    public static void CloseWhileSuppressingExceptions(Exception ex, params IDisposable[] objects)
    {
        CloseWhileSuppressingExceptions(ex, DummyArrays.AsList(objects));
    }

    /// <summary>
    /// Closes all given <code>Closeable</code>s, suppressing all thrown Throwables in {@code ex}. Even
    /// if a {@link Error} is thrown all given closeable are closed.
    /// </summary>
    /// <remarks>@see#closeWhileHandlingException(Closeable...)</remarks>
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
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(firstError);
        }
    }

    /// <summary>
    /// Closes all given <code>Closeable</code>s, ignoring all thrown exceptions. Some of the <code>
    /// Closeable</code>s may be null, they are ignored.
    /// </summary>
    /// <param name = "objects">objects to call <code>close()</code> on</param>
    public static void CloseWhileHandlingException(params IDisposable[] objects)
    {
        CloseWhileHandlingException(DummyArrays.AsList(objects));
    }

    /// <summary>
    /// Closes all given <code>Closeable</code>s, ignoring all thrown non {@link Error} exceptions.
    /// Even if a {@link Error} is thrown all given closeable are closed.
    /// </summary>
    /// <remarks>@see#closeWhileHandlingException(Closeable...)</remarks>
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
            //java->c# port: added 2 exceptions to pass trough any errors
            catch (InvalidOperationException)
            {
                throw;
            }
            catch (NotImplementedException)
            {
                throw;
            }
            catch (Exception e) when (e.IsBad())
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

            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(firstError);
        }
    }

    /// <summary>
    /// Wrapping the given {@link InputStream} in a reader using a {@link CharsetDecoder}. Unlike
    /// Java's defaults this reader will throw an exception if your it detects the read charset doesn't
    /// match the expected {@link Charset}.
    /// 
    /// <p>Decoding readers are useful to load configuration files, stopword lists or synonym files to
    /// detect character set problems. However, it's not recommended to use as a common purpose reader.
    /// </summary>
    /// <param name = "stream">the stream to wrap in a reader</param>
    /// <param name = "charSet">the expected charset</param>
    /// <returns>a wrapping reader</returns>
    public static System.IO.StreamReader GetDecodingReader(System.IO.Stream stream, Encoding charSet)
    {
        var resEncoding = Encoding.GetEncoding(charSet.CodePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
        //CharsetDecoder charSetDecoder = charSet.NewDecoder().OnMalformedInput(CodingErrorAction.REPORT).OnUnmappableCharacter(CodingErrorAction.REPORT);
        return new System.IO.StreamReader(stream, resEncoding);
    }

    /// <summary>
    /// Wrap all calls to {@link Class#getResource(String)} or {@link
    /// Class#getResourceAsStream(String)} using this method to enforce existence of the resource. This
    /// code works around those methods returning {@code null} to signal non-existence.
    /// </summary>
    /// <param name = "resource">return value of above methods</param>
    /// <param name = "name">of resource</param>
    /// <returns>the resource passed in if existent</returns>
    /// <exception cref = "FileNotFoundException">if resource was not found</exception>
    public static T RequireResourceNonNull<T>(T resource, string name)
    {
        if (resource == null)
        {
            throw new FileNotFoundException("The resource '" + name + "' was not found.");
        }

        return resource;
    }

    /// <summary>
    /// Deletes all given files, ignoring all thrown Throwables.
    /// 
    /// <p>Note that the files should not be null.
    /// </summary>
    public static void DeleteFilesIgnoringExceptions(Lucene.Store.Directory dir, ICollection<string> files)
    {
        foreach (string name in files)
        {
            try
            {
                dir.DeleteFile(name);
            }
            catch (Exception _)
            {
            }
        }
    }

    /// <summary>
    /// Deletes all given files, ignoring all thrown Throwables.
    /// 
    /// <p>Note that the files should not be null.
    /// </summary>
    public static void DeleteFilesIgnoringExceptions(Lucene.Store.Directory dir, params string[] files)
    {
        DeleteFilesIgnoringExceptions(dir, DummyArrays.AsList(files));
    }

    /// <summary>
    /// Deletes all given files, suppressing all thrown Throwables in {@code ex}.
    /// 
    /// <p>Note that the files should not be null.
    /// </summary>
    public static void DeleteFilesSuppressingExceptions(Exception ex, Lucene.Store.Directory dir, ICollection<string> files)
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
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(firstError);
        }
    }

    /// <summary>
    /// Deletes all given files, suppressing all thrown Throwables in {@code ex}.
    /// 
    /// <p>Note that the files should not be null.
    /// </summary>
    public static void DeleteFilesSuppressingExceptions(Exception ex, Lucene.Store.Directory dir, params string[] files)
    {
        DeleteFilesSuppressingExceptions(ex, dir, DummyArrays.AsList(files));
    }

    /// <summary>
    /// Deletes all given file names. Some of the file names may be null; they are ignored. After
    /// everything is deleted, the method either throws the first exception it hit while deleting, or
    /// completes normally if there were no exceptions.
    /// </summary>
    /// <param name = "dir">Directory to delete files from</param>
    /// <param name = "names">file names to delete</param>
    public static void DeleteFiles(Lucene.Store.Directory dir, IEnumerable<string> names)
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
    /// Deletes all given files, ignoring all thrown Throwables.
    /// 
    /// <p>Some of the files may be null, if so they are ignored.
    /// </summary>
    public static void DeleteFilesIgnoringExceptions(params System.IO.FileSystemInfo[] files)
    {
        DeleteFilesIgnoringExceptions(DummyArrays.AsList(files));
    }

    /// <summary>
    /// Deletes all given files, ignoring all thrown Throwables.
    /// 
    /// <p>Some of the files may be null, if so they are ignored.
    /// </summary>
    public static void DeleteFilesIgnoringExceptions(ICollection<System.IO.FileSystemInfo> files)
    {
        foreach (System.IO.FileSystemInfo name in files)
        {
            if (name != null)
            {
                try
                {
                    Files.Delete(name);
                }
                catch (Exception _)
                {
                }
            }
        }
    }

    /// <summary>
    /// Deletes all given files, suppressing all thrown Throwables in {@code ex}.
    /// 
    /// <p>Some of the files may be null, if so they are ignored.
    /// </summary>
    public static void DeleteFilesSuppressingExceptions(Exception ex, params System.IO.DirectoryInfo[] files)
    {
        DeleteFilesSuppressingExceptions(ex, DummyArrays.AsList(files));
    }

    /// <summary>
    /// Deletes all given files, suppressing all thrown Throwables in {@code ex}.
    /// 
    /// <p>Some of the files may be null, if so they are ignored.
    /// </summary>
    public static void DeleteFilesSuppressingExceptions(Exception ex, ICollection<System.IO.DirectoryInfo> files)
    {
        foreach (System.IO.DirectoryInfo name in files)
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
    /// Deletes all given <code>Path</code>s, if they exist. Some of the <code>File</code>s may be
    /// null; they are ignored. After everything is deleted, the method either throws the first
    /// exception it hit while deleting, or completes normally if there were no exceptions.
    /// </summary>
    /// <param name = "files">files to delete</param>
    public static void DeleteFilesIfExist(params System.IO.FileSystemInfo[] files)
    {
        DeleteFilesIfExist(DummyArrays.AsList(files));
    }

    /// <summary>
    /// Deletes all given <code>Path</code>s, if they exist. Some of the <code>File</code>s may be
    /// null; they are ignored. After everything is deleted, the method either throws the first
    /// exception it hit while deleting, or completes normally if there were no exceptions.
    /// </summary>
    /// <param name = "files">files to delete</param>
    public static void DeleteFilesIfExist(ICollection<System.IO.FileSystemInfo> files)
    {
        Exception th = null;
        foreach (System.IO.FileSystemInfo file in files)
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
    public static void Rm(params System.IO.FileSystemInfo[] locations)
    {
        LinkedHashMap<System.IO.FileSystemInfo, Exception> unremoved = Rm(new LinkedHashMap<System.IO.FileSystemInfo, Exception>(), locations);
        if (!unremoved.IsEmpty())
        {
            StringBuilder b = new StringBuilder("Could not remove the following files (in the order of attempts):\n");
            foreach (KeyValuePair<System.IO.FileSystemInfo, Exception> kv in unremoved.EntrySet())
            {
                b.Append("   ").Append(kv.GetKey().ToAbsolutePath()).Append(": ").Append(kv.GetValue()).Append("\n");
            }

            throw new System.IO.IOException(b.ToString());
        }
    }

    private static LinkedHashMap<System.IO.FileSystemInfo, Exception> Rm(LinkedHashMap<System.IO.FileSystemInfo, Exception> unremoved, params System.IO.FileSystemInfo[] locations)
    {
        if (locations != null)
        {
            foreach (System.IO.FileSystemInfo location in locations)
            {
                // TODO: remove this leniency!
                if (location != null && Files.Exists(location))
                {
                    try
                    {
                        Files.WalkFileTree(location, new AnonymousFileVisitor(unremoved));
                    }
                    catch (System.IO.IOException impossible)
                    {
                        throw new InvalidOperationException("visitor threw exception", impossible);
                    }
                }
            }
        }

        return unremoved;
    }

    private sealed class AnonymousFileVisitor : FileVisitor<System.IO.FileSystemInfo>
    {
        private LinkedHashMap<FileSystemInfo, Exception> unremoved;

        public AnonymousFileVisitor(LinkedHashMap<FileSystemInfo, Exception> unremoved)
        {
            this.unremoved = unremoved;
        }

        public override FileVisitResult PreVisitDirectory(System.IO.FileSystemInfo dir, BasicFileAttributes attrs)
        {
            return FileVisitResult.CONTINUE;
        }

        public override FileVisitResult PostVisitDirectory(System.IO.FileSystemInfo dir, System.IO.IOException impossible)
        {
            if (!(impossible == null))
                throw new InvalidOperationException("impossible==null");
            try
            {
                Files.Delete(dir);
            }
            catch (System.IO.IOException e)
            {
                unremoved.Put(dir, e);
            }

            return FileVisitResult.CONTINUE;
        }

        public override FileVisitResult VisitFile(System.IO.FileSystemInfo file, BasicFileAttributes attrs)
        {
            try
            {
                Files.Delete(file);
            }
            catch (System.IO.IOException exc)
            {
                unremoved.Put(file, exc);
            }

            return FileVisitResult.CONTINUE;
        }

        public override FileVisitResult VisitFileFailed(System.IO.FileSystemInfo file, System.IO.IOException exc)
        {
            if (exc != null)
            {
                unremoved.Put(file, exc);
            }

            return FileVisitResult.CONTINUE;
        }
    }

    /// <summary>
    /// This utility method takes a previously caught (non-null) {@code Throwable} and rethrows either
    /// the original argument if it was a subclass of the {@code IOException} or an {@code
    /// RuntimeException} with the cause set to the argument.
    /// 
    /// <p>This method <strong>never returns any value</strong>, even though it declares a return value
    /// of type {@link Error}. The return value declaration is very useful to let the compiler know
    /// that the code path following the invocation of this method is unreachable. So in most cases the
    /// invocation of this method will be guarded by an {@code if} and used together with a {@code
    /// throw} statement, as in:
    /// 
    /// <pre>{@code
    /// if (t != null) throw IOUtils.rethrowAlways(t)
    /// }</pre>
    /// </summary>
    /// <param name = "th">The throwable to rethrow, <strong>must not be null</strong>.</param>
    /// <returns>This method always results in an exception, it never returns any value. See method
    ///     documentation for details and usage example.</returns>
    /// <exception cref = "IOException">if the argument was an instance of IOException</exception>
    /// <exception cref = "RuntimeException">with the {@link RuntimeException#getCause()} set to the argument, if
    ///     it was not an instance of IOException.</exception>
    public static Exception RethrowAlways(Exception th)
    {
        if (th == null)
        {
            throw new InvalidOperationException("rethrow argument must not be null.");
        }

        if (th is System.IO.IOException)
        {
            ExceptionDispatchInfo.Throw(th);
        }

        if (!th.IsBad())
        {
            ExceptionDispatchInfo.Throw(th);
        }

        throw new Exception(th.Message, th);
    }

    /// <summary>
    /// Ensure that any writes to the given file is written to the storage device that contains it.
    /// </summary>
    /// <param name = "fileToSync">the file to fsync</param>
    /// <param name = "isDir">if true, the given file is a directory (we open for read and ignore IOExceptions,
    ///     because not all file systems and operating systems allow to fsync on a directory)</param>
    public static void Fsync(System.IO.FileSystemInfo fileToSync, bool isDir)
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
                throw new System.IO.FileNotFoundException(fileToSync.ToString());
            }

            return;
        }

        using (FileChannel file = FileChannel.Open(fileToSync, isDir ? OpenOption.READ : OpenOption.WRITE))
        {
            try
            {
                file.Force(true);
            }
            catch (System.IO.IOException e)
            {
                if (isDir)
                {
                    if (!((Constants.LINUX || Constants.MAC_OS_X) == false))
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
        IOUtils.Dispose(collection.Stream().Filter(Objects.NonNull).Map(((t) => (IDisposable)(WrapperUtils.Create(() => consumer(t))))).ToArray());
    }
}