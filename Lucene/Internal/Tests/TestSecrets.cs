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
    /// Return the accessor to internal secrets for an <see cref="IndexReader"/>.
    /// </summary>
    public static IIndexPackageAccess GetIndexPackageAccess()
    {
        EnsureCallerForGetter();
        if (indexWriterAccess == null)
        {
            EnsureInitialized(typeof(IndexWriter));
        }

        return Objects.RequireNonNull(indexPackageAccess);
    }

    /// <summary>
    /// Return the accessor to internal secrets for an <see cref="ConcurrentMergeScheduler"/>.
    /// </summary>
    public static ConcurrentMergeSchedulerAccess GetConcurrentMergeSchedulerAccess()
    {
        EnsureCallerForGetter();
        if (cmsAccess == null)
        {
            EnsureInitialized(typeof(ConcurrentMergeScheduler));
        }

        return Objects.RequireNonNull(cmsAccess);
    }

    /// <summary>
    /// Return the accessor to internal secrets for an <see cref="SegmentReader"/>.
    /// </summary>
    public static ISegmentReaderAccess GetSegmentReaderAccess()
    {
        EnsureCallerForGetter();
        if (segmentReaderAccess == null)
        {
            EnsureInitialized(typeof(SegmentReader));
        }

        return Objects.RequireNonNull(segmentReaderAccess);
    }

    /// <summary>
    /// Return the accessor to internal secrets for an <see cref="IndexWriter"/>.
    /// </summary>
    public static IIndexWriterAccess GetIndexWriterAccess()
    {
        EnsureCallerForGetter();
        if (indexWriterAccess == null)
        {
            EnsureInitialized(typeof(IndexWriter));
        }

        return Objects.RequireNonNull(indexWriterAccess);
    }

    /// <summary>
    /// Return the accessor to internal secrets for an <see cref="FilterIndexInput"/>.
    /// </summary>
    public static FilterIndexInputAccess GetFilterInputIndexAccess()
    {
        EnsureCallerForGetter();
        if (filterIndexInputAccess == null)
        {
            EnsureInitialized(typeof(FilterIndexInput));
        }

        return Objects.RequireNonNull(filterIndexInputAccess);
    }

    /// <summary>
    /// For internal initialization only.
    /// </summary>
    public static void SetIndexWriterAccess(IIndexWriterAccess indexWriterAccess)
    {
        EnsureCallerForSetter(typeof(IndexWriter), () => TestSecrets.indexWriterAccess);
        TestSecrets.indexWriterAccess = indexWriterAccess;
    }

    /// <summary>
    /// For internal initialization only.
    /// </summary>
    public static void SetIndexPackageAccess(IIndexPackageAccess indexPackageAccess)
    {
        EnsureCallerForSetter(typeof(IndexWriter), () => TestSecrets.indexPackageAccess);
        TestSecrets.indexPackageAccess = indexPackageAccess;
    }

    /// <summary>
    /// For internal initialization only.
    /// </summary>
    public static void SetConcurrentMergeSchedulerAccess(ConcurrentMergeSchedulerAccess cmsAccess)
    {
        EnsureCallerForSetter(typeof(ConcurrentMergeScheduler), () => TestSecrets.cmsAccess);
        TestSecrets.cmsAccess = cmsAccess;
    }

    /// <summary>
    /// For internal initialization only.
    /// </summary>
    public static void SetSegmentReaderAccess(ISegmentReaderAccess segmentReaderAccess)
    {
        EnsureCallerForSetter(typeof(SegmentReader), () => TestSecrets.segmentReaderAccess);
        TestSecrets.segmentReaderAccess = segmentReaderAccess;
    }

    /// <summary>
    /// For internal initialization only.
    /// </summary>
    public static void SetFilterInputIndexAccess(FilterIndexInputAccess filterIndexInputAccess)
    {
        EnsureCallerForSetter(typeof(FilterIndexInput), () => TestSecrets.filterIndexInputAccess);
        TestSecrets.filterIndexInputAccess = filterIndexInputAccess;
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
