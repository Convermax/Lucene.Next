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
    private static readonly MethodHandles.Lookup LOOKUP = MethodHandles.Lookup();
    private static readonly StackWalker SW_CLASSNAME = StackWalker.GetInstance(Set.Of(Option.DROP_METHOD_INFO), 3);
    private static readonly StackWalker SW_CLASSREF = StackWalker.GetInstance(Set.Of(Option.DROP_METHOD_INFO, Option.RETAIN_CLASS_REFERENCE), 3);
    private static void EnsureInitialized(Type clazz)
    {
        try
        {
            LOOKUP.EnsureInitialized(clazz);
        }
        catch (IllegalAccessException e)
        {
            throw new InvalidOperationException(e);
        }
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
        EnsureCallerForSetter(typeof(Lucene.Index.IndexWriter), TestSecrets.indexWriterAccess);
        TestSecrets.indexWriterAccess = indexWriterAccess;
    }

    /// <summary>
    /// For internal initialization only.
    /// </summary>
    public static void SetIndexPackageAccess(IndexPackageAccess indexPackageAccess)
    {
        EnsureCallerForSetter(typeof(Lucene.Index.IndexWriter), TestSecrets.indexPackageAccess);
        TestSecrets.indexPackageAccess = indexPackageAccess;
    }

    /// <summary>
    /// For internal initialization only.
    /// </summary>
    public static void SetConcurrentMergeSchedulerAccess(ConcurrentMergeSchedulerAccess cmsAccess)
    {
        EnsureCallerForSetter(typeof(ConcurrentMergeScheduler), TestSecrets.cmsAccess);
        TestSecrets.cmsAccess = cmsAccess;
    }

    /// <summary>
    /// For internal initialization only.
    /// </summary>
    public static void SetSegmentReaderAccess(SegmentReaderAccess segmentReaderAccess)
    {
        EnsureCallerForSetter(typeof(SegmentReader), TestSecrets.segmentReaderAccess);
        TestSecrets.segmentReaderAccess = segmentReaderAccess;
    }

    /// <summary>
    /// For internal initialization only.
    /// </summary>
    public static void SetFilterInputIndexAccess(FilterIndexInputAccess filterIndexInputAccess)
    {
        EnsureCallerForSetter(typeof(FilterIndexInput), TestSecrets.filterIndexInputAccess);
        TestSecrets.filterIndexInputAccess = filterIndexInputAccess;
    }

    private static void EnsureCallerForSetter(Type allowedCaller, object needsNull)
    {
        bool validCaller = SW_CLASSREF.Walk(((s) => s.Skip(2).Limit(1).Map(StackFrame.GetDeclaringClass()).AnyMatch(allowedCaller.Equals())));
        if (!validCaller || needsNull != null)
        {
            throw new IllegalCallerException("The accessor can only be set once by " + allowedCaller.GetName() + ".");
        }
    }

    private static void EnsureCallerForGetter()
    {
        bool validCaller = SW_CLASSNAME.Walk(((s) => s.Skip(2).Limit(1).Map(StackFrame.GetClassName()).AnyMatch(((c) => c.StartsWith("org.apache.lucene.tests.") || c.Equals("org.apache.lucene.index.TestClassloadingDeadlock")))));
        if (!validCaller)
        {
            throw new IllegalCallerException("Lucene TestSecrets can only be used by the test-framework.");
        }
    }
}