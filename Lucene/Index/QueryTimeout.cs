namespace Lucene.Index;

/// <summary>
/// Called to determine whether to stop processing a query
/// </summary>
/// <returns>true if the query should stop, false otherwise</returns>
public delegate bool QueryTimeout();
