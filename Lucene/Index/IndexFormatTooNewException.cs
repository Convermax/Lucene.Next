using J2N;

namespace Lucene.Index;

public class IndexFormatTooNewException : System.IO.IOException
{
    private readonly string resourceDescription;
    private readonly int version;
    private readonly int minVersion;
    private readonly int maxVersion;
    /// <summary>
    /// Creates an {@code IndexFormatTooNewException}
    /// </summary>
    /// <param name = "resourceDescription">describes the file that was too new</param>
    /// <param name = "version">the version of the file that was too new</param>
    /// <param name = "minVersion">the minimum version accepted</param>
    /// <param name = "maxVersion">the maximum version accepted</param>
    /// <remarks>@lucene.internal</remarks>
    public IndexFormatTooNewException(string resourceDescription, int version, int minVersion, int maxVersion) : base("Format version is not supported (resource " + resourceDescription + "): " + version + " (needs to be between " + minVersion + " and " + maxVersion + ")")
    {
        this.resourceDescription = resourceDescription;
        this.version = version;
        this.minVersion = minVersion;
        this.maxVersion = maxVersion;
    }

    /// <summary>
    /// Creates an {@code IndexFormatTooNewException}
    /// </summary>
    /// <param name = "in">the open file that's too new</param>
    /// <param name = "version">the version of the file that was too new</param>
    /// <param name = "minVersion">the minimum version accepted</param>
    /// <param name = "maxVersion">the maximum version accepted</param>
    /// <remarks>@lucene.internal</remarks>
    public IndexFormatTooNewException(Lucene.Store.DataInput @in, int version, int minVersion, int maxVersion) : this(Objects.ToString(@in), version, minVersion, maxVersion)
    {
    }

    /// <summary>
    /// Returns a description of the file that was too new
    /// </summary>
    public virtual string GetResourceDescription()
    {
        return resourceDescription;
    }

    /// <summary>
    /// Returns the version of the file that was too new
    /// </summary>
    public virtual int GetVersion()
    {
        return version;
    }

    /// <summary>
    /// Returns the maximum version accepted
    /// </summary>
    public virtual int GetMaxVersion()
    {
        return maxVersion;
    }

    /// <summary>
    /// Returns the minimum version accepted
    /// </summary>
    public virtual int GetMinVersion()
    {
        return minVersion;
    }
}
