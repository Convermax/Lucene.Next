using Lucene.Store;

namespace Lucene.Codecs;

/// <summary>
/// A read-only <see cref="Directory"/> that consists of a view over a compound file.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="CompoundFormat"/>
public abstract class CompoundDirectory : Directory
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    protected CompoundDirectory()
    {
    }

    /// <summary>
    /// <para>
    /// Checks consistency of this directory.
    /// </para>
    /// <para>
    /// Note that this may be costly in terms of I/O, e.g. may involve computing a checksum value
    /// against large data files.
    /// </para>
    /// </summary>
    public abstract void CheckIntegrity();
    /// <summary>
    /// Not implemented
    /// </summary>
    /// <exception cref="NotSupportedException">always: not supported by CFS</exception>
    public override void DeleteFile(string name)
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// Not implemented
    /// </summary>
    /// <exception cref="NotSupportedException">always: not supported by CFS</exception>
    public override void Rename(string from, string to)
    {
        throw new NotSupportedException();
    }

    public override void SyncMetaData()
    {
    }

    public sealed override void CopyFrom(Directory from, string src, string dest, IOContext context)
    {
        throw new NotSupportedException();
    }

    public override IndexOutput CreateOutput(string name, IOContext context)
    {
        throw new NotSupportedException();
    }

    public override IndexOutput CreateTempOutput(string prefix, string suffix, IOContext context)
    {
        throw new NotSupportedException();
    }

    public override void Sync(ICollection<string> names)
    {
        throw new NotSupportedException();
    }

    public override Lucene.Store.Lock ObtainLock(string name)
    {
        throw new NotSupportedException();
    }
}
