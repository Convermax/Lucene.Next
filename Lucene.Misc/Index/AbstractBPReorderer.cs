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

namespace Lucene.Misc.Index;
public abstract class AbstractBPReorderer : IndexReorderer
{
    /// <summary>
    /// Minimum size of partitions. The algorithm will stop recursing when reaching partitions below
    /// this number of documents: 32.
    /// </summary>
    public static readonly int DEFAULT_MIN_PARTITION_SIZE = 32;
    /// <summary>
    /// Default maximum number of iterations per recursion level: 20. Higher numbers of iterations
    /// typically don't help significantly.
    /// </summary>
    public static readonly int DEFAULT_MAX_ITERS = 20;
    protected int minPartitionSize = DEFAULT_MIN_PARTITION_SIZE;
    protected int maxIters = DEFAULT_MAX_ITERS;
    protected double ramBudgetMB;
    public AbstractBPReorderer()
    {
        // 10% of the available heap size by default
        SetRAMBudgetMB(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1024D / 1024D / 10D);
    }

    /// <summary>
    /// Set the minimum partition size, when the algorithm stops recursing, 32 by default.
    /// </summary>
    public virtual void SetMinPartitionSize(int minPartitionSize)
    {
        if (minPartitionSize < 1)
        {
            throw new ArgumentException("minPartitionSize must be at least 1, got " + minPartitionSize);
        }

        this.minPartitionSize = minPartitionSize;
    }

    /// <summary>
    /// Set the maximum number of iterations on each recursion level, 20 by default. Experiments
    /// suggests that values above 20 do not help much. However, values below 20 can be used to trade
    /// effectiveness for faster reordering.
    /// </summary>
    public virtual void SetMaxIters(int maxIters)
    {
        if (maxIters < 1)
        {
            throw new ArgumentException("maxIters must be at least 1, got " + maxIters);
        }

        this.maxIters = maxIters;
    }

    /// <summary>
    /// Set the amount of RAM that graph partitioning is allowed to use. More RAM allows running
    /// faster. If not enough RAM is provided, a {@link NotEnoughRAMException} will be thrown. This is
    /// 10% of the total heap size by default.
    /// </summary>
    public virtual void SetRAMBudgetMB(double ramBudgetMB)
    {
        this.ramBudgetMB = ramBudgetMB;
    }

    /// <summary>
    /// Exception that is thrown when not enough RAM is available.
    /// </summary>
    public class NotEnoughRAMException : Exception
    {
        internal NotEnoughRAMException(string message) : base(message)
        {
        }
    }

    public abstract Lucene.Index.Sorter.DocMap ComputeDocMap(Lucene.Index.CodecReader reader, Lucene.Store.Directory tempDir, Executor executor);
}