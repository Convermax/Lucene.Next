namespace Lucene.Util;

public delegate
    /// <summary>
    /// Performs this operation on the given argument.
    /// </summary>
    /// <param name = "value">the value to accept</param>
    /// <exception cref = "IOException">if producing the result throws an {@link IOException}</exception>
    void IOIntConsumer(int value);
