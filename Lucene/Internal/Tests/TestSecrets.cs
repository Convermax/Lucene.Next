using System.Diagnostics;
using System.Runtime.CompilerServices;
using Lucene.Index;
using Lucene.Store;

namespace Lucene.Internal.Tests;

/// <summary>
/// A set of static methods returning accessors for internal, package-private functionality in
/// Lucene. All getters may only be called by the Lucene Test Framework module. Setters are
/// initialized once on startup.
/// </summary>
public sealed class TestSecrets
{
    private static void EnsureInitialized(Type clazz)
    {
        RuntimeHelpers.RunClassConstructor(clazz.TypeHandle);
    }

    private static IIndexPackageAccess indexPackageAccess;
    private static ConcurrentMergeSchedulerAccess cmsAccess;
    private static ISegmentReaderAccess segmentReaderAccess;
    private static IIndexWriterAccess indexWriterAccess;
    private static FilterIndexInputAccess filterIndexInputAccess;
    private TestSecrets()
    {
    }

    /// <summary>
    /// For internal initialization only.
    /// </summary>
    public static IIndexPackageAccess IndexPackageAccess
    {
        get
        {
            EnsureCallerForGetter();
            if (indexWriterAccess == null)
            {
                EnsureInitialized(typeof(IndexWriter));
            }

            return Objects.RequireNonNull(indexPackageAccess);
        }
        set
        {
            EnsureCallerForSetter(typeof(IndexWriter), () => TestSecrets.indexPackageAccess);
            TestSecrets.indexPackageAccess = value;
        }
    }

    /// <summary>
    /// For internal initialization only.
    /// </summary>
    public static ConcurrentMergeSchedulerAccess ConcurrentMergeSchedulerAccess
    {
        get
        {
            EnsureCallerForGetter();
            if (cmsAccess == null)
            {
                EnsureInitialized(typeof(ConcurrentMergeScheduler));
            }

            return Objects.RequireNonNull(cmsAccess);
        }
        set
        {
            EnsureCallerForSetter(typeof(ConcurrentMergeScheduler), () => TestSecrets.cmsAccess);
            TestSecrets.cmsAccess = value;
        }
    }

    /// <summary>
    /// For internal initialization only.
    /// </summary>
    public static ISegmentReaderAccess SegmentReaderAccess
    {
        get
        {
            EnsureCallerForGetter();
            if (segmentReaderAccess == null)
            {
                EnsureInitialized(typeof(SegmentReader));
            }

            return Objects.RequireNonNull(segmentReaderAccess);
        }
        set
        {
            EnsureCallerForSetter(typeof(SegmentReader), () => TestSecrets.segmentReaderAccess);
            TestSecrets.segmentReaderAccess = value;
        }
    }

    /// <summary>
    /// For internal initialization only.
    /// </summary>
    public static IIndexWriterAccess IndexWriterAccess
    {
        get
        {
            EnsureCallerForGetter();
            if (indexWriterAccess == null)
            {
                EnsureInitialized(typeof(IndexWriter));
            }

            return Objects.RequireNonNull(indexWriterAccess);
        }
        set
        {
            EnsureCallerForSetter(typeof(IndexWriter), () => TestSecrets.indexWriterAccess);
            TestSecrets.indexWriterAccess = value;
        }
    }

    /// <summary>
    /// For internal initialization only.
    /// </summary>
    public static FilterIndexInputAccess FilterInputIndexAccess
    {
        get
        {
            EnsureCallerForGetter();
            if (filterIndexInputAccess == null)
            {
                EnsureInitialized(typeof(FilterIndexInput));
            }

            return Objects.RequireNonNull(filterIndexInputAccess);
        }
        set
        {
            EnsureCallerForSetter(typeof(FilterIndexInput), () => TestSecrets.filterIndexInputAccess);
            TestSecrets.filterIndexInputAccess = value;
        }
    }

    // Java looks for the caller on the stack, but .NET leaves frames out when it optimises. Here the
    // allowed caller is the class whose static constructor is running: for anyone else that constructor
    // runs first and has set the accessor by then.
    private static void EnsureCallerForSetter(Type allowedCaller, Func<object> needsNull)
    {
        EnsureInitialized(allowedCaller);
        if (needsNull() != null)
        {
            throw new IllegalCallerException("The accessor can only be set once by " + allowedCaller.GetName() + ".");
        }
    }

    private static void EnsureCallerForGetter()
    {
        var trace = new StackTrace();
        bool validCaller = trace.GetFrames().Skip(2).Take(1).Select(v => v.GetMethod().DeclaringType).Any((c) => c.FullName.StartsWith("Lucene.Tests.", StringComparison.Ordinal) || c.Equals("Lucene.Index.TestClassloadingDeadlock"));
        if (!validCaller)
        {
            throw new IllegalCallerException("Lucene TestSecrets can only be used by the test-framework.");
        }
    }
}
