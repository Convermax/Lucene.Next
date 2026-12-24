namespace Lucene.Util;

/// <summary>
/// Applies this function to the given argument.
/// </summary>
/// <param name = "t">the function argument</param>
/// <returns>the function result</returns>
/// <exception cref = "IOException">if producing the result throws an {@link IOException}</exception>
public delegate R IOFunction<T, R>(T t);
