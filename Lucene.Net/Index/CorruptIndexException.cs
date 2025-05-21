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
public class CorruptIndexException : System.IO.IOException
{
    private readonly string message;
    private readonly string resourceDescription;
    /// <summary>
    /// Create exception with a message only
    /// </summary>
    public CorruptIndexException(string message, Org.Apache.Lucene.Store.DataInput input) : this(message, input, null)
    {
    }

    /// <summary>
    /// Create exception with a message only
    /// </summary>
    public CorruptIndexException(string message, Org.Apache.Lucene.Store.DataOutput output) : this(message, output, null)
    {
    }

    /// <summary>
    /// Create exception with message and root cause.
    /// </summary>
    public CorruptIndexException(string message, Org.Apache.Lucene.Store.DataInput input, Exception cause) : this(message, Objects.ToString(input), cause)
    {
    }

    /// <summary>
    /// Create exception with message and root cause.
    /// </summary>
    public CorruptIndexException(string message, Org.Apache.Lucene.Store.DataOutput output, Exception cause) : this(message, Objects.ToString(output), cause)
    {
    }

    /// <summary>
    /// Create exception with a message only
    /// </summary>
    public CorruptIndexException(string message, string resourceDescription) : this(message, resourceDescription, null)
    {
    }

    /// <summary>
    /// Create exception with message and root cause.
    /// </summary>
    public CorruptIndexException(string message, string resourceDescription, Exception cause) : base(Objects.ToString(message) + " (resource=" + resourceDescription + ")", cause)
    {
        this.resourceDescription = resourceDescription;
        this.message = message;
    }

    /// <summary>
    /// Returns a description of the file that was corrupted
    /// </summary>
    public virtual string GetResourceDescription()
    {
        return resourceDescription;
    }

    /// <summary>
    /// Returns the original exception message without the corrupted file description.
    /// </summary>
    public virtual string GetOriginalMessage()
    {
        return message;
    }
}