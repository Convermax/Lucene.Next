using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Internal.Tests;
public sealed class TestSecrets
{
    static TestSecrets()
    {
        Action<Type> ensureInitialized = ((clazz) =>
        {
            try
            {
                // A no-op forName here has a side-effect of ensuring the class is loaded and
                // initialized.
                // This only happens once. We could just leverage the JLS and invoke a static
                // method (or a constructor) on the target class but the method below seems simpler.
                // TODO: In Java 15 there's MethodHandles.lookup().ensureInitialized(clazz)
                Class.ForName(clazz.GetName());
            }
            catch (ClassNotFoundException e)
            {
                throw new Exception(e);
            }
        });
        ensureInitialized.Accept(typeof(ConcurrentMergeScheduler));
        ensureInitialized.Accept(typeof(SegmentReader));
        ensureInitialized.Accept(typeof(Org.Apache.Lucene.Index.IndexWriter));
        ensureInitialized.Accept(typeof(FilterIndexInput));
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
        EnsureCaller();
        return Objects.RequireNonNull(indexPackageAccess);
    }

    /// <summary>
    /// Return the accessor to internal secrets for an {@link ConcurrentMergeScheduler}.
    /// </summary>
    public static ConcurrentMergeSchedulerAccess GetConcurrentMergeSchedulerAccess()
    {
        EnsureCaller();
        return Objects.RequireNonNull(cmsAccess);
    }

    /// <summary>
    /// Return the accessor to internal secrets for an {@link SegmentReader}.
    /// </summary>
    public static SegmentReaderAccess GetSegmentReaderAccess()
    {
        EnsureCaller();
        return Objects.RequireNonNull(segmentReaderAccess);
    }

    /// <summary>
    /// Return the accessor to internal secrets for an {@link IndexWriter}.
    /// </summary>
    public static IndexWriterAccess GetIndexWriterAccess()
    {
        EnsureCaller();
        return Objects.RequireNonNull(indexWriterAccess);
    }

    /// <summary>
    /// Return the accessor to internal secrets for an {@link FilterIndexInput}.
    /// </summary>
    public static FilterIndexInputAccess GetFilterInputIndexAccess()
    {
        EnsureCaller();
        return Objects.RequireNonNull(filterIndexInputAccess);
    }

    /// <summary>
    /// For internal initialization only.
    /// </summary>
    public static void SetIndexWriterAccess(IndexWriterAccess indexWriterAccess)
    {
        EnsureNull(TestSecrets.indexWriterAccess);
        TestSecrets.indexWriterAccess = indexWriterAccess;
    }

    /// <summary>
    /// For internal initialization only.
    /// </summary>
    public static void SetIndexPackageAccess(IndexPackageAccess indexPackageAccess)
    {
        EnsureNull(TestSecrets.indexPackageAccess);
        TestSecrets.indexPackageAccess = indexPackageAccess;
    }

    /// <summary>
    /// For internal initialization only.
    /// </summary>
    public static void SetConcurrentMergeSchedulerAccess(ConcurrentMergeSchedulerAccess cmsAccess)
    {
        EnsureNull(TestSecrets.cmsAccess);
        TestSecrets.cmsAccess = cmsAccess;
    }

    /// <summary>
    /// For internal initialization only.
    /// </summary>
    public static void SetSegmentReaderAccess(SegmentReaderAccess segmentReaderAccess)
    {
        EnsureNull(TestSecrets.segmentReaderAccess);
        TestSecrets.segmentReaderAccess = segmentReaderAccess;
    }

    /// <summary>
    /// For internal initialization only.
    /// </summary>
    public static void SetFilterInputIndexAccess(FilterIndexInputAccess filterIndexInputAccess)
    {
        EnsureNull(TestSecrets.filterIndexInputAccess);
        TestSecrets.filterIndexInputAccess = filterIndexInputAccess;
    }

    private static void EnsureNull(object ob)
    {
        if (ob != null)
        {
            throw new InvalidOperationException("The accessor is already set. It can only be called from inside Lucene Core.");
        }
    }

    private static void EnsureCaller()
    {
        bool validCaller = StackWalker.GetInstance().Walk(((s) => s.Skip(2).Limit(1).Map(StackFrame.GetClassName()).AllMatch(((c) => c.StartsWith("org.apache.lucene.tests.")))));
        if (!validCaller)
        {
            throw new NotSupportedException("Lucene TestSecrets can only be used by the test-framework.");
        }
    }
}