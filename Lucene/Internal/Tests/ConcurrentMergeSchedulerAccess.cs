using Lucene.Index;

namespace Lucene.Internal.Tests;

/// <summary>
/// Access to <c>Lucene.Index.ConcurrentMergeScheduler</c> internals exposed to the test
/// framework.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public delegate void ConcurrentMergeSchedulerAccess(ConcurrentMergeScheduler cms);
