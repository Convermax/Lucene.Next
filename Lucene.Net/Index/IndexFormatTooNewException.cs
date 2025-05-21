using Org.Apache.Lucene.Store;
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
    public IndexFormatTooNewException(Org.Apache.Lucene.Store.DataInput @in, int version, int minVersion, int maxVersion) : this(Objects.ToString(@in), version, minVersion, maxVersion)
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