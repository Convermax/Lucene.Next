using static Lucene.Index.MergePolicy;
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

namespace Lucene.Index;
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

    public override Lucene.Store.Directory WrapForMerge(Lucene.Index.MergePolicy.OneMerge merge, Lucene.Store.Directory @in)
    {
        return @in;
    }

    public MergeScheduler Clone()
    {
        return this;
    }

    public override Executor GetIntraMergeExecutor(Lucene.Index.MergePolicy.OneMerge merge)
    {
        throw new NotSupportedException("NoMergeScheduler does not support merges");
    }
}