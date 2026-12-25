using Lucene.Index;
using System.Globalization;

namespace Lucene.Tests.Util;

/// <summary>
/// Randomizes the CPU core count seen by {@link ConcurrentMergeScheduler} so that it varies its
/// dynamic defaults. This also "fixes" the core count from the master seed so it will always be the
/// same on reproduce.
/// </summary>
internal sealed class SetupAndRestoreCpuCoreCount : IBeforeAfterCallback
{
    public void Before()
    {
        int numCores = TestUtil.NextInt(LuceneTestCaseParent.Random(), 1, 4);
        JavaSystem.SetProperty(ConcurrentMergeScheduler.DEFAULT_CPU_CORE_COUNT_PROPERTY, numCores.ToString(CultureInfo.InvariantCulture));
    }

    public void After()
    {
        JavaSystem.ClearProperty(ConcurrentMergeScheduler.DEFAULT_CPU_CORE_COUNT_PROPERTY);
    }
}
