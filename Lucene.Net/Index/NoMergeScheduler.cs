using static Org.Apache.Lucene.Index.MergePolicy;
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

namespace Org.Apache.Lucene.Index;
public sealed class NoMergeScheduler : MergeScheduler
{
    /// <summary>
    /// The single instance of {@link NoMergeScheduler}
    /// </summary>
    public static readonly MergeScheduler INSTANCE = new NoMergeScheduler();
    private NoMergeScheduler()
    {
    }

    public override void Dispose()
    {
    }

    public override void Merge(MergeSource mergeSource, MergeTrigger trigger)
    {
    }

    public override Org.Apache.Lucene.Store.Directory WrapForMerge(Org.Apache.Lucene.Index.MergePolicy.OneMerge merge, Org.Apache.Lucene.Store.Directory @in)
    {
        return @in;
    }

    public MergeScheduler Clone()
    {
        return this;
    }

    public override Executor GetIntraMergeExecutor(Org.Apache.Lucene.Index.MergePolicy.OneMerge merge)
    {
        throw new NotSupportedException("NoMergeScheduler does not support merges");
    }
}