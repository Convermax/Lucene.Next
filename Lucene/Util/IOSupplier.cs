namespace Lucene.Util;

/// <summary>
/// Gets the result.
/// </summary>
/// <returns>the result</returns>
/// <exception cref="IOException">if producing the result throws an <see cref="IOException"/></exception>
public delegate T IOSupplier<T>();
