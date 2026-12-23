using Lucene.Index;
using Lucene.Store;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Internal.Tests;
public sealed class TestSecrets
{
    private static void EnsureInitialized(Type clazz)
    {
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(clazz.TypeHandle);
    }

    private static IndexPackageAccess indexPackageAccess;
    private static ConcurrentMergeSchedulerAccess cmsAccess;
    private static SegmentReaderAccess segmentReaderAccess;
    private static IndexWriterAccess indexWriterAccess;
    private static FilterIndexInputAccess filterIndexInputAccess;
    private TestSecrets()
    {
    }

    /// <summary>
    /// Return the accessor to internal secrets for an {@link IndexReader}.
    /// </summary>
    public static IndexPackageAccess GetIndexPackageAccess()
    {
        EnsureCallerForGetter();
        if (indexWriterAccess == null)
        {
            EnsureInitialized(typeof(Lucene.Index.IndexWriter));
        }

        return Objects.RequireNonNull(indexPackageAccess);
    }

    /// <summary>
    /// Return the accessor to internal secrets for an {@link ConcurrentMergeScheduler}.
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
    /// Return the accessor to internal secrets for an {@link SegmentReader}.
    /// </summary>
    public static SegmentReaderAccess GetSegmentReaderAccess()
    {
        EnsureCallerForGetter();
        if (segmentReaderAccess == null)
        {
            EnsureInitialized(typeof(SegmentReader));
        }

        return Objects.RequireNonNull(segmentReaderAccess);
    }

    /// <summary>
    /// Return the accessor to internal secrets for an {@link IndexWriter}.
    /// </summary>
    public static IndexWriterAccess GetIndexWriterAccess()
    {
        EnsureCallerForGetter();
        if (indexWriterAccess == null)
        {
            EnsureInitialized(typeof(Lucene.Index.IndexWriter));
        }

        return Objects.RequireNonNull(indexWriterAccess);
    }

    /// <summary>
    /// Return the accessor to internal secrets for an {@link FilterIndexInput}.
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
    public static void SetIndexWriterAccess(IndexWriterAccess indexWriterAccess)
    {
        EnsureCallerForSetter(typeof(Lucene.Index.IndexWriter), () => TestSecrets.indexWriterAccess);
        TestSecrets.indexWriterAccess = indexWriterAccess;
    }

    /// <summary>
    /// For internal initialization only.
    /// </summary>
    public static void SetIndexPackageAccess(IndexPackageAccess indexPackageAccess)
    {
        EnsureCallerForSetter(typeof(Lucene.Index.IndexWriter), () => TestSecrets.indexPackageAccess);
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
    public static void SetSegmentReaderAccess(SegmentReaderAccess segmentReaderAccess)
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
        var trace = new System.Diagnostics.StackTrace();
        bool validCaller = trace.GetFrames().Skip(2).Take(1).Select(v => v.GetMethod().DeclaringType).Any(((c) => c.FullName.StartsWith("Lucene.Tests.", StringComparison.Ordinal) || c.Equals("Lucene.Index.TestClassloadingDeadlock")));
        if (!validCaller)
        {
            throw new IllegalCallerException("Lucene TestSecrets can only be used by the test-framework.");
        }
    }
}