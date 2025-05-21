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
public class SerialMergeScheduler : MergeScheduler
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public SerialMergeScheduler()
    {
    }

    /// <summary>
    /// Just do the merges in sequence. We do this "synchronized" so that even if the application is
    /// using multiple threads, only one merge may run at a time.
    /// </summary>
    public override void Merge(MergeSource mergeSource, MergeTrigger trigger)
    {
        lock (this)
        {
            while (true)
            {
                MergePolicy.OneMerge merge = mergeSource.GetNextMerge();
                if (merge == null)
                {
                    break;
                }

                mergeSource.Merge(merge);
            }
        }
    }

    public override void Dispose()
    {
    }
}