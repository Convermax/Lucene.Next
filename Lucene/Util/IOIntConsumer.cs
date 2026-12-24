namespace Lucene.Util;

/// <summary>
/// Performs this operation on the given argument.
/// </summary>
/// <param name="value">the value to accept</param>
/// <exception cref="IOException">if producing the result throws an <see cref="IOException"/></exception>
public delegate
    void IOIntConsumer(int value);
