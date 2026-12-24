using System.Reflection;
using J2N;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestNoMergeScheduler : LuceneTestCase
{
    public virtual void DoTestNoMergeScheduler()
    {
        MergeScheduler ms = NoMergeScheduler.INSTANCE;
        ms.Dispose();
        ms.Merge(null, RandomPicks.RandomFrom(Random(), Enum.GetValues<MergeTrigger>()));
    }

    public virtual void TestFinalSingleton()
    {
        AssertTrue(typeof(NoMergeScheduler).IsSealed);
        ConstructorInfo[] ctors = typeof(NoMergeScheduler).GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        AssertEquals("expected 1 private ctor only: " + DummyArrays.ToString(ctors), 1, ctors.Length);
        AssertTrue("that 1 should be private: " + ctors[0], ctors[0].IsPrivate);
    }

    public virtual void TestMethodsOverridden()
    {
        // Ensures that all methods of MergeScheduler are overridden. That's
        // important to ensure that NoMergeScheduler overrides everything, so that
        // no unexpected behavior/error occurs
        foreach (MethodInfo m in typeof(NoMergeScheduler).GetMethods())
        {
            // getDeclaredMethods() returns just those methods that are declared on
            // NoMergeScheduler. getMethods() returns those that are visible in that
            // context, including ones from Object. So just filter out Object. If in
            // the future MergeScheduler will extend a different class than Object,
            // this will need to change.
            if (m.DeclaringType != typeof(object))
            {
                AssertTrue(m + " is not overridden !", m.DeclaringType == typeof(NoMergeScheduler));
            }
        }
    }
}
