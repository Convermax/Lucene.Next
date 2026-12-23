using Lucene.Index;
using Lucene.Util;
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
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Store;
public abstract class Directory : IDisposable
{
    /// <summary>
    /// Returns names of all files stored in this directory. The output must be in sorted (UTF-16,
    /// java's {@link String#compareTo}) order.
    /// </summary>
    /// <exception cref = "IOException">in case of I/O error</exception>
    public abstract string[] ListAll();
    /// <summary>
    /// Removes an existing file in the directory.
    /// 
    /// <p>This method must throw either {@link NoSuchFileException} or {@link FileNotFoundException}
    /// if {@code name} points to a non-existing file.
    /// </summary>
    /// <param name = "name">the name of an existing file.</param>
    /// <exception cref = "IOException">in case of I/O error</exception>
    public abstract void DeleteFile(string name);
    /// <summary>
    /// Returns the byte length of a file in the directory.
    /// 
    /// <p>This method must throw either {@link NoSuchFileException} or {@link FileNotFoundException}
    /// if {@code name} points to a non-existing file.
    /// </summary>
    /// <param name = "name">the name of an existing file.</param>
    /// <exception cref = "IOException">in case of I/O error</exception>
    public abstract long FileLength(string name);
    /// <summary>
    /// Creates a new, empty file in the directory and returns an {@link IndexOutput} instance for
    /// appending data to this file.
    /// 
    /// <p>This method must throw {@link java.nio.file.FileAlreadyExistsException} if the file already
    /// exists.
    /// </summary>
    /// <param name = "name">the name of the file to create.</param>
    /// <exception cref = "IOException">in case of I/O error</exception>
    public abstract Lucene.Store.IndexOutput CreateOutput(string name, Lucene.Store.IOContext context);
    /// <summary>
    /// Creates a new, empty, temporary file in the directory and returns an {@link IndexOutput}
    /// instance for appending data to this file.
    /// 
    /// <p>The temporary file name (accessible via {@link IndexOutput#getName()}) will start with
    /// {@code prefix}, end with {@code suffix} and have a reserved file extension {@code .tmp}.
    /// </summary>
    public abstract Lucene.Store.IndexOutput CreateTempOutput(string prefix, string suffix, Lucene.Store.IOContext context);
    /// <summary>
    /// Ensures that any writes to these files are moved to stable storage (made durable).
    /// 
    /// <p>Lucene uses this to properly commit changes to the index, to prevent a machine/OS crash from
    /// corrupting the index.
    /// </summary>
    /// <remarks>@see#syncMetaData()</remarks>
    public abstract void Sync(ICollection<string> names);
    /// <summary>
    /// Ensures that directory metadata, such as recent file renames, are moved to stable storage.
    /// </summary>
    /// <remarks>@see#sync(Collection)</remarks>
    public abstract void SyncMetaData();
    /// <summary>
    /// Renames {@code source} file to {@code dest} file where {@code dest} must not already exist in
    /// the directory.
    /// 
    /// <p>It is permitted for this operation to not be truly atomic, for example both {@code source}
    /// and {@code dest} can be visible temporarily in {@link #listAll()}. However, the implementation
    /// of this method must ensure the content of {@code dest} appears as the entire {@code source}
    /// atomically. So once {@code dest} is visible for readers, the entire content of previous {@code
    /// source} is visible.
    /// 
    /// <p>This method is used by IndexWriter to publish commits.
    /// </summary>
    public abstract void Rename(string source, string dest);
    /// <summary>
    /// Opens a stream for reading an existing file.
    /// 
    /// <p>This method must throw either {@link NoSuchFileException} or {@link FileNotFoundException}
    /// if {@code name} points to a non-existing file.
    /// </summary>
    /// <param name = "name">the name of an existing file.</param>
    /// <exception cref = "IOException">in case of I/O error</exception>
    public abstract IndexInput OpenInput(string name, Lucene.Store.IOContext context);
    /// <summary>
    /// Opens a checksum-computing stream for reading an existing file.
    /// 
    /// <p>This method must throw either {@link NoSuchFileException} or {@link FileNotFoundException}
    /// if {@code name} points to a non-existing file.
    /// </summary>
    /// <param name = "name">the name of an existing file.</param>
    /// <exception cref = "IOException">in case of I/O error</exception>
    public virtual Lucene.Store.ChecksumIndexInput OpenChecksumInput(string name)
    {
        return new BufferedChecksumIndexInput(OpenInput(name, IOContext.READONCE));
    }

    /// <summary>
    /// Acquires and returns a {@link Lock} for a file with the given name.
    /// </summary>
    /// <param name = "name">the name of the lock file</param>
    /// <exception cref = "LockObtainFailedException">(optional specific exception) if the lock could not be
    ///     obtained because it is currently held elsewhere.</exception>
    /// <exception cref = "IOException">if any i/o error occurs attempting to gain the lock</exception>
    public abstract Lucene.Store.Lock ObtainLock(string name);
    /// <summary>
    /// Closes the directory.
    /// </summary>
    public abstract void Dispose();
    /// <summary>
    /// Copies an existing {@code src} file from directory {@code from} to a non-existent file {@code
    /// dest} in this directory. The given IOContext is only used for opening the destination file.
    ///
    /// <p>Any per-file bookkeeping performed by {@link #createOutput} must also cover copied files;
    /// most implementations should delegate to {@link #copyThroughCreateOutput}.
    /// </summary>
    public abstract void CopyFrom(Lucene.Store.Directory from, string src, string dest, Lucene.Store.IOContext context);

    /// <summary>
    /// Copies {@code src} from {@code from} to {@code dest} in this directory via {@link
    /// #createOutput}. On failure, deletes the file named {@code dest} from {@code this} — subclasses
    /// whose {@link #createOutput} maps {@code dest} to a different physical file must override {@link
    /// #copyFrom} and clean up that file instead.
    /// </summary>
    protected void CopyThroughCreateOutput(Lucene.Store.Directory from, string src, string dest, IOContext context)
    {
        try
        {
            using (IndexInput @is = from.OpenInput(src, IOContext.READONCE))
            using (Lucene.Store.IndexOutput os = CreateOutput(dest, context))
            {
                os.CopyBytes(@is, @is.Length());
            }
        }
        catch (Exception t)
        {
            IOUtils.DeleteFilesSuppressingExceptions(t, this, dest);
            throw;
        }
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + '@' + Integer.ToHexString(GetHashCode());
    }

    /// <summary>
    /// Ensures this directory is still open.
    /// </summary>
    /// <exception cref = "AlreadyClosedException">if this directory is closed.</exception>
    public virtual void EnsureOpen()
    {
    }

    /// <summary>
    /// Returns a set of files currently pending deletion in this directory.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public abstract ISet<string> GetPendingDeletions();
    /// <summary>
    /// Creates a file name for a temporary file. The name will start with {@code prefix}, end with
    /// {@code suffix} and have a reserved file extension {@code .tmp}.
    /// </summary>
    /// <remarks>@see#createTempOutput(String, String, IOContext)</remarks>
    protected static string GetTempFileName(string prefix, string suffix, long counter)
    {
        return IndexFileNames.SegmentFileName(prefix, suffix + "_" + LongUtils.ToString(counter, Character.MaxRadix), "tmp");
    }
}