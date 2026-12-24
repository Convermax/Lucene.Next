using Lucene.Store;

namespace Lucene.Index;

/// <summary>
/// This exception is thrown when Lucene detects an index that is newer than this Lucene version.
/// </summary>
public class IndexFormatTooNewException : IOException
{
    private readonly string resourceDescription;
    private readonly int version;
    private readonly int minVersion;
    private readonly int maxVersion;
    /// <summary>
    /// Creates an <c>IndexFormatTooNewException</c>
    /// </summary>
    /// <param name="resourceDescription">describes the file that was too new</param>
    /// <param name="version">the version of the file that was too new</param>
    /// <param name="minVersion">the minimum version accepted</param>
    /// <param name="maxVersion">the maximum version accepted</param>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public IndexFormatTooNewException(string resourceDescription, int version, int minVersion, int maxVersion) : base("Format version is not supported (resource " + resourceDescription + "): " + version + " (needs to be between " + minVersion + " and " + maxVersion + ")")
    {
        this.resourceDescription = resourceDescription;
        this.version = version;
        this.minVersion = minVersion;
        this.maxVersion = maxVersion;
    }

    /// <summary>
    /// Creates an <c>IndexFormatTooNewException</c>
    /// </summary>
    /// <param name="in">the open file that's too new</param>
    /// <param name="version">the version of the file that was too new</param>
    /// <param name="minVersion">the minimum version accepted</param>
    /// <param name="maxVersion">the maximum version accepted</param>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public IndexFormatTooNewException(DataInput @in, int version, int minVersion, int maxVersion) : this(Objects.ToString(@in), version, minVersion, maxVersion)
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
