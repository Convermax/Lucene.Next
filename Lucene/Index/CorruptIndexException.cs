using Lucene.Store;

namespace Lucene.Index;

/// <summary>
/// This exception is thrown when Lucene detects an inconsistency in the index.
/// </summary>
public class CorruptIndexException : IOException
{
    private readonly string message;
    private readonly string resourceDescription;
    /// <summary>
    /// Create exception with a message only
    /// </summary>
    public CorruptIndexException(string message, DataInput input) : this(message, input, null)
    {
    }

    /// <summary>
    /// Create exception with a message only
    /// </summary>
    public CorruptIndexException(string message, DataOutput output) : this(message, output, null)
    {
    }

    /// <summary>
    /// Create exception with message and root cause.
    /// </summary>
    public CorruptIndexException(string message, DataInput input, Exception cause) : this(message, Objects.ToString(input), cause)
    {
    }

    /// <summary>
    /// Create exception with message and root cause.
    /// </summary>
    public CorruptIndexException(string message, DataOutput output, Exception cause) : this(message, Objects.ToString(output), cause)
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
