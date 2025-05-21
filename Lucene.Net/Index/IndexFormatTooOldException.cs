using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Index;
public class IndexFormatTooOldException : System.IO.IOException
{
    private readonly string resourceDescription;
    private readonly string reason;
    private readonly int version;
    private readonly int minVersion;
    private readonly int maxVersion;
    /// <summary>
    /// Creates an {@code IndexFormatTooOldException}.
    /// </summary>
    /// <param name = "resourceDescription">describes the file that was too old</param>
    /// <param name = "reason">the reason for this exception if the version is not available</param>
    /// <remarks>@lucene.internal</remarks>
    public IndexFormatTooOldException(string resourceDescription, string reason) : base("Format version is not supported (resource " + resourceDescription + "): " + reason + ". This version of Lucene only supports indexes created with release " + Version.MIN_SUPPORTED_MAJOR + ".0 and later by default.")
    {
        this.resourceDescription = resourceDescription;
        this.reason = reason;
        this.version = null;
        this.minVersion = null;
        this.maxVersion = null;
    }

    /// <summary>
    /// Creates an {@code IndexFormatTooOldException}.
    /// </summary>
    /// <param name = "in">the open file that's too old</param>
    /// <param name = "reason">the reason for this exception if the version is not available</param>
    /// <remarks>@lucene.internal</remarks>
    public IndexFormatTooOldException(Org.Apache.Lucene.Store.DataInput @in, string reason) : this(Objects.ToString(@in), reason)
    {
    }

    /// <summary>
    /// Creates an {@code IndexFormatTooOldException}.
    /// </summary>
    /// <param name = "resourceDescription">describes the file that was too old</param>
    /// <param name = "version">the version of the file that was too old</param>
    /// <param name = "minVersion">the minimum version accepted</param>
    /// <param name = "maxVersion">the maximum version accepted</param>
    /// <remarks>@lucene.internal</remarks>
    public IndexFormatTooOldException(string resourceDescription, int version, int minVersion, int maxVersion) : base("Format version is not supported (resource " + resourceDescription + "): " + version + " (needs to be between " + minVersion + " and " + maxVersion + "). This version of Lucene only supports indexes created with release " + Version.MIN_SUPPORTED_MAJOR + ".0 and later.")
    {
        this.resourceDescription = resourceDescription;
        this.version = version;
        this.minVersion = minVersion;
        this.maxVersion = maxVersion;
        this.reason = null;
    }

    /// <summary>
    /// Creates an {@code IndexFormatTooOldException}.
    /// </summary>
    /// <param name = "in">the open file that's too old</param>
    /// <param name = "version">the version of the file that was too old</param>
    /// <param name = "minVersion">the minimum version accepted</param>
    /// <param name = "maxVersion">the maximum version accepted</param>
    /// <remarks>@lucene.internal</remarks>
    public IndexFormatTooOldException(Org.Apache.Lucene.Store.DataInput @in, int version, int minVersion, int maxVersion) : this(Objects.ToString(@in), version, minVersion, maxVersion)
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
    /// Otherwise <code>null</code>
    /// </summary>
    public virtual string GetReason()
    {
        return reason;
    }

    /// <summary>
    /// Returns the version of the file that was too old. This method will return <code>null</code> if
    /// an alternative {@link #getReason()} is provided.
    /// </summary>
    public virtual int GetVersion()
    {
        return version;
    }

    /// <summary>
    /// Returns the maximum version accepted. This method will return <code>null</code> if an
    /// alternative {@link #getReason()} is provided.
    /// </summary>
    public virtual int GetMaxVersion()
    {
        return maxVersion;
    }

    /// <summary>
    /// Returns the minimum version accepted This method will return <code>null</code> if an
    /// alternative {@link #getReason()} is provided.
    /// </summary>
    public virtual int GetMinVersion()
    {
        return minVersion;
    }
}