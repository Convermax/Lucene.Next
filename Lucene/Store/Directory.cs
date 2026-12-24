using Lucene.Index;
using Lucene.Util;

namespace Lucene.Store;

/// <summary>
/// <para>
/// A <c>Directory</c> provides an abstraction layer for storing a list of files. A directory
/// contains only files (no sub-folder hierarchy).
/// </para>
/// <para>
/// Implementing classes must comply with the following:
/// </para>
/// <list type="bullet">
/// <item><description>A file in a directory can be created (<c>CreateOutput</c>), appended to, then closed.</description></item>
/// <item><description>A file open for writing may not be available for read access until the corresponding <see cref="IndexOutput"/> is closed.</description></item>
/// <item><description>Once a file is created it must only be opened for input (<c>OpenInput</c>), or deleted
///       (<c>DeleteFile</c>). Calling <c>CreateOutput</c> on an existing file must throw <c>java.nio.file.FileAlreadyExistsException</c>.</description></item>
/// </list>
/// <para>
/// <b>NOTE:</b> If your application requires external synchronization, you should <b>not</b>
/// synchronize on the <c>Directory</c> implementation instance as this may cause deadlock; use
/// your own (non-Lucene) objects instead.
/// </para>
/// </summary>
/// <seealso cref="FSDirectory"/>
/// <seealso cref="ByteBuffersDirectory"/>
/// <seealso cref="FilterDirectory"/>
public abstract class Directory : IDisposable
{
    /// <summary>
    /// Returns names of all files stored in this directory. The output must be in sorted (UTF-16,
    /// java's <c>string.CompareTo</c>) order.
    /// </summary>
    /// <exception cref="IOException">in case of I/O error</exception>
    public abstract string[] ListAll();
    /// <summary>
    /// <para>
    /// Removes an existing file in the directory.
    /// </para>
    /// <para>
    /// This method must throw either <see cref="FileNotFoundException"/> or <see cref="FileNotFoundException"/>
    /// if <c>name</c> points to a non-existing file.
    /// </para>
    /// </summary>
    /// <param name="name">the name of an existing file.</param>
    /// <exception cref="IOException">in case of I/O error</exception>
    public abstract void DeleteFile(string name);
    /// <summary>
    /// <para>
    /// Returns the byte length of a file in the directory.
    /// </para>
    /// <para>
    /// This method must throw either <see cref="FileNotFoundException"/> or <see cref="FileNotFoundException"/>
    /// if <c>name</c> points to a non-existing file.
    /// </para>
    /// </summary>
    /// <param name="name">the name of an existing file.</param>
    /// <exception cref="IOException">in case of I/O error</exception>
    public abstract long FileLength(string name);
    /// <summary>
    /// <para>
    /// Creates a new, empty file in the directory and returns an <see cref="IndexOutput"/> instance for
    /// appending data to this file.
    /// </para>
    /// <para>
    /// This method must throw <c>java.nio.file.FileAlreadyExistsException</c> if the file already
    /// exists.
    /// </para>
    /// </summary>
    /// <param name="name">the name of the file to create.</param>
    /// <exception cref="IOException">in case of I/O error</exception>
    public abstract IndexOutput CreateOutput(string name, IOContext context);
    /// <summary>
    /// <para>
    /// Creates a new, empty, temporary file in the directory and returns an <see cref="IndexOutput"/>
    /// instance for appending data to this file.
    /// </para>
    /// <para>
    /// The temporary file name (accessible via <see cref="IndexOutput.GetName()"/>) will start with
    /// <c>prefix</c>, end with <c>suffix</c> and have a reserved file extension <c>.tmp</c>.
    /// </para>
    /// </summary>
    public abstract IndexOutput CreateTempOutput(string prefix, string suffix, IOContext context);
    /// <summary>
    /// <para>
    /// Ensures that any writes to these files are moved to stable storage (made durable).
    /// </para>
    /// <para>
    /// Lucene uses this to properly commit changes to the index, to prevent a machine/OS crash from
    /// corrupting the index.
    /// </para>
    /// </summary>
    /// <seealso cref="SyncMetaData()"/>
    public abstract void Sync(ICollection<string> names);
    /// <summary>
    /// Ensures that directory metadata, such as recent file renames, are moved to stable storage.
    /// </summary>
    /// <seealso cref="Sync(ICollection{string})"/>
    public abstract void SyncMetaData();
    /// <summary>
    /// <para>
    /// Renames <c>source</c> file to <c>dest</c> file where <c>dest</c> must not already exist in
    /// the directory.
    /// </para>
    /// <para>
    /// It is permitted for this operation to not be truly atomic, for example both <c>source</c>
    /// and <c>dest</c> can be visible temporarily in <see cref="ListAll()"/>. However, the implementation
    /// of this method must ensure the content of <c>dest</c> appears as the entire <c>source</c>
    /// atomically. So once <c>dest</c> is visible for readers, the entire content of previous <c>source</c> is visible.
    /// </para>
    /// <para>
    /// This method is used by IndexWriter to publish commits.
    /// </para>
    /// </summary>
    public abstract void Rename(string source, string dest);
    /// <summary>
    /// <para>
    /// Opens a stream for reading an existing file.
    /// </para>
    /// <para>
    /// This method must throw either <see cref="FileNotFoundException"/> or <see cref="FileNotFoundException"/>
    /// if <c>name</c> points to a non-existing file.
    /// </para>
    /// </summary>
    /// <param name="name">the name of an existing file.</param>
    /// <exception cref="IOException">in case of I/O error</exception>
    public abstract IndexInput OpenInput(string name, IOContext context);
    /// <summary>
    /// <para>
    /// Opens a checksum-computing stream for reading an existing file.
    /// </para>
    /// <para>
    /// This method must throw either <see cref="FileNotFoundException"/> or <see cref="FileNotFoundException"/>
    /// if <c>name</c> points to a non-existing file.
    /// </para>
    /// </summary>
    /// <param name="name">the name of an existing file.</param>
    /// <exception cref="IOException">in case of I/O error</exception>
    public virtual ChecksumIndexInput OpenChecksumInput(string name)
    {
        return new BufferedChecksumIndexInput(OpenInput(name, IOContext.READONCE));
    }

    /// <summary>
    /// Acquires and returns a <see cref="Lock"/> for a file with the given name.
    /// </summary>
    /// <param name="name">the name of the lock file</param>
    /// <exception cref="LockObtainFailedException">(optional specific exception) if the lock could not be
    ///     obtained because it is currently held elsewhere.</exception>
    /// <exception cref="IOException">if any i/o error occurs attempting to gain the lock</exception>
    public abstract Lock ObtainLock(string name);
    /// <summary>
    /// Closes the directory.
    /// </summary>
    public abstract void Dispose();
    /// <summary>
    /// <para>
    /// Copies an existing <c>src</c> file from directory <c>from</c> to a non-existent file <c>dest</c> in this directory. The given IOContext is only used for opening the destination file.
    /// </para>
    /// <para>
    /// Any per-file bookkeeping performed by <see cref="CreateOutput"/> must also cover copied files;
    /// most implementations should delegate to <see cref="CopyThroughCreateOutput"/>.
    /// </para>
    /// </summary>
    public abstract void CopyFrom(Directory from, string src, string dest, IOContext context);

    /// <summary>
    /// Copies <c>src</c> from <c>from</c> to <c>dest</c> in this directory via <see cref="CreateOutput"/>. On failure, deletes the file named <c>dest</c> from <c>this</c> — subclasses
    /// whose <see cref="CreateOutput"/> maps <c>dest</c> to a different physical file must override <see cref="CopyFrom"/> and clean up that file instead.
    /// </summary>
    protected void CopyThroughCreateOutput(Directory from, string src, string dest, IOContext context)
    {
        try
        {
            using (IndexInput @is = from.OpenInput(src, IOContext.READONCE))
            using (IndexOutput os = CreateOutput(dest, context))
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
    /// <exception cref="ObjectDisposedException">if this directory is closed.</exception>
    protected internal virtual void EnsureOpen()
    {
    }

    /// <summary>
    /// Returns a set of files currently pending deletion in this directory.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public abstract ISet<string> GetPendingDeletions();
    /// <summary>
    /// Creates a file name for a temporary file. The name will start with <c>prefix</c>, end with
    /// <c>suffix</c> and have a reserved file extension <c>.tmp</c>.
    /// </summary>
    /// <seealso cref="CreateTempOutput(string, string, IOContext)"/>
    protected static string GetTempFileName(string prefix, string suffix, long counter)
    {
        return IndexFileNames.SegmentFileName(prefix, suffix + "_" + LongUtils.ToString(counter, Character.MaxRadix), "tmp");
    }
}
