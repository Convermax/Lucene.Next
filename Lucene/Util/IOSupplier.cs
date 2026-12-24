namespace Lucene.Util;

    /// <summary>
/// Gets the result.
/// </summary>
/// <returns>the result</returns>
/// <exception cref = "IOException">if producing the result throws an {@link IOException}</exception>
public delegate T IOSupplier<T>();
