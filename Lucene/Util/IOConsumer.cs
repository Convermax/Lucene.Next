namespace Lucene.Util;

/// <summary>
/// Performs this operation on the given argument.
/// </summary>
/// <param name="input">the input argument</param>
/// <exception cref="IOException">if producing the result throws an <see cref="IOException"/></exception>
public delegate void IOConsumer<T>(T input);
