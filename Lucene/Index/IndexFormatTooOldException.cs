using Lucene.Store;

namespace Lucene.Index;

/// <summary>
/// This exception is thrown when Lucene detects an index that is too old for this Lucene version
/// </summary>
public class IndexFormatTooOldException : IOException
{
    private readonly string resourceDescription;
    private readonly string reason;
    private readonly int? version;
    private readonly int? minVersion;
    private readonly int? maxVersion;
    /// <summary>
    /// Creates an <c>IndexFormatTooOldException</c>.
    /// </summary>
    /// <param name="resourceDescription">describes the file that was too old</param>
    /// <param name="reason">the reason for this exception if the version is not available</param>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public IndexFormatTooOldException(string resourceDescription, string reason) : base("Format version is not supported (resource " + resourceDescription + "): " + reason + ". This version of Lucene only supports indexes created with release " + Version.MIN_SUPPORTED_MAJOR + ".0 and later by default.")
    {
        this.resourceDescription = resourceDescription;
        this.reason = reason;
        this.version = null;
        this.minVersion = null;
        this.maxVersion = null;
    }

    /// <summary>
    /// Creates an <c>IndexFormatTooOldException</c>.
    /// </summary>
    /// <param name="in">the open file that's too old</param>
    /// <param name="reason">the reason for this exception if the version is not available</param>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public IndexFormatTooOldException(DataInput @in, string reason) : this(Objects.ToString(@in), reason)
    {
    }

    /// <summary>
    /// Creates an <c>IndexFormatTooOldException</c>.
    /// </summary>
    /// <param name="resourceDescription">describes the file that was too old</param>
    /// <param name="version">the version of the file that was too old</param>
    /// <param name="minVersion">the minimum version accepted</param>
    /// <param name="maxVersion">the maximum version accepted</param>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public IndexFormatTooOldException(string resourceDescription, int? version, int? minVersion, int? maxVersion) : base("Format version is not supported (resource " + resourceDescription + "): " + version + " (needs to be between " + minVersion + " and " + maxVersion + "). This version of Lucene only supports indexes created with release " + Version.MIN_SUPPORTED_MAJOR + ".0 and later.")
    {
        this.resourceDescription = resourceDescription;
        this.version = version;
        this.minVersion = minVersion;
        this.maxVersion = maxVersion;
        this.reason = null;
    }

    /// <summary>
    /// Creates an <c>IndexFormatTooOldException</c>.
    /// </summary>
    /// <param name="in">the open file that's too old</param>
    /// <param name="version">the version of the file that was too old</param>
    /// <param name="minVersion">the minimum version accepted</param>
    /// <param name="maxVersion">the maximum version accepted</param>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public IndexFormatTooOldException(DataInput @in, int version, int minVersion, int maxVersion) : this(Objects.ToString(@in), version, minVersion, maxVersion)
    {
    }

    /// <summary>
    /// Returns a description of the file that was too old
    /// </summary>
    public virtual string GetResourceDescription()
    {
        return resourceDescription;
    }

    /// <summary>
    /// Returns an optional reason for this exception if the version information was not available.
    /// Otherwise <c>null</c>
    /// </summary>
    public virtual string GetReason()
    {
        return reason;
    }

    /// <summary>
    /// Returns the version of the file that was too old. This method will return <c>null</c> if
    /// an alternative <see cref="GetReason()"/> is provided.
    /// </summary>
    public virtual int? GetVersion()
    {
        return version;
    }

    /// <summary>
    /// Returns the maximum version accepted. This method will return <c>null</c> if an
    /// alternative <see cref="GetReason()"/> is provided.
    /// </summary>
    public virtual int? GetMaxVersion()
    {
        return maxVersion;
    }

    /// <summary>
    /// Returns the minimum version accepted This method will return <c>null</c> if an
    /// alternative <see cref="GetReason()"/> is provided.
    /// </summary>
    public virtual int? GetMinVersion()
    {
        return minVersion;
    }
}
