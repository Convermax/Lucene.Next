namespace Lucene.Support;

public enum ByteOrder
{
    BigEndian,
    LittleEndian,
}

/// <summary>Reading more from a buffer than it has left</summary>
public class BufferUnderflowException : Exception;

/// <summary>Writing more into a buffer than it has room for</summary>
public class BufferOverflowException : Exception;
