using Lucene.Internal.Hppc;
using Lucene.Store;
using Lucene.Util;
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

namespace Lucene.Tests.Store;
public class SerialIOCountingDirectory : FilterDirectory
{
    private sealed class PerThreadData
    {
        internal bool pendingFetch = false;
    }

    // 4096 bytes per page
    private static readonly int PAGE_SHIFT = 12;
    // Assumed number of pages that are read ahead
    private static readonly int PAGE_READAHEAD = 4;
    private readonly LongAdder counter = new LongAdder();
    private readonly CloseableThreadLocal<PerThreadData> perThreadData = new AnonymousCloseableThreadLocal();
    private sealed class AnonymousCloseableThreadLocal : CloseableThreadLocal<PerThreadData>
    {
        protected override PerThreadData InitialValue()
        {
            return new PerThreadData();
        }
    }

    /// <summary>
    /// Sole constructor.
    /// </summary>
    public SerialIOCountingDirectory(Lucene.Store.Directory @in) : base(@in)
    {
    }

    public override void Dispose()
    {
        perThreadData.Dispose();
        base.Dispose();
    }

    /// <summary>
    /// Return the number of I/O request performed serially.
    /// </summary>
    public virtual long Count()
    {
        return counter.Sum();
    }

    public override Lucene.Store.ChecksumIndexInput OpenChecksumInput(string name)
    {
        // sequential access, count 1 for the whole file
        counter.Increment();
        return base.OpenChecksumInput(name);
    }

    public override IndexInput OpenInput(string name, Lucene.Store.IOContext context)
    {
        if (context.Hints().Contains(FileTypeHint.INDEX))
        {
            // expected to be small and fit in the page cache, only count 1 at open time
            counter.Increment();
            return base.OpenInput(name, context);
        }

        return new SerializedIOCountingIndexInput(this, base.OpenInput(name, context), context);
    }

    private class SerializedIOCountingIndexInput : IndexInput
    {
        private readonly IndexInput @in;
        private readonly long sliceOffset, sliceLength;
        private readonly Lucene.Store.IOContext context;
        private readonly LongHashSet pendingPages = new LongHashSet();
        private long currentPage = long.MinValue;
        public SerializedIOCountingIndexInput(SerialIOCountingDirectory pclass, IndexInput @in, Lucene.Store.IOContext context) : this(pclass, @in, context, 0L, @in.Length())
        {
        }

        public SerializedIOCountingIndexInput(SerialIOCountingDirectory pclass, IndexInput @in, Lucene.Store.IOContext context, long offset, long length) : base(@in.ToString())
        {
            this.pclass = pclass;
            this.@in = @in;
            this.sliceOffset = offset;
            this.sliceLength = length;
            this.context = context;
        }

        private void OnRead(long offset, int len)
        {
            if (len == 0)
            {
                return;
            }

            long firstPage = (sliceOffset + offset) >> PAGE_SHIFT;
            long lastPage = (sliceOffset + offset + len - 1) >> PAGE_SHIFT;
            for (long page = firstPage; page <= lastPage; ++page)
            {
                long readAheadUpto;
                if (context.Hints().Contains(DataAccessHint.RANDOM))
                {
                    readAheadUpto = currentPage;
                }
                else
                {
                    // Assume that the next few pages are always free to read thanks to read-ahead.
                    readAheadUpto = currentPage + PAGE_READAHEAD;
                }

                if (pendingPages.Contains(page) == false && (page < currentPage || page > readAheadUpto))
                {
                    this.pclass.counter.Increment();
                }

                currentPage = page;
            }

            var data = this.pclass.perThreadData.Get();
            data.pendingFetch = false;
        }

        public override bool Prefetch(long offset, long length)
        {
            long firstPage = (sliceOffset + offset) >> PAGE_SHIFT;
            long lastPage = (sliceOffset + offset + length - 1) >> PAGE_SHIFT;
            long readAheadUpto;
            if (context.Hints().Contains(DataAccessHint.RANDOM))
            {
                readAheadUpto = currentPage;
            }
            else
            {
                // Assume that the next few pages are always free to read thanks to read-ahead.
                readAheadUpto = currentPage + PAGE_READAHEAD;
            }

            var data = this.pclass.perThreadData.Get();
            if (firstPage >= currentPage && lastPage <= readAheadUpto)
            {
            }
            else if (data.pendingFetch == false)
            {
                // If multiple prefetch calls are performed without a readXXX() call in-between, count a
                // single increment as these I/O requests can be performed in parallel.
                this.pclass.counter.Increment();
                pendingPages.Clear();
                data.pendingFetch = true;
            }

            for (long page = firstPage; page <= lastPage; ++page)
            {
                pendingPages.Add(page);
            }

            return true;
        }

        public override byte ReadByte()
        {
            OnRead(GetFilePointer(), sizeof(byte));
            return @in.ReadByte();
        }

        public override void ReadBytes(byte[] b, int offset, int len)
        {
            OnRead(GetFilePointer(), len);
            @in.ReadBytes(b, offset, len);
        }

        public override void Dispose()
        {
            @in.Dispose();
        }

        public override long GetFilePointer()
        {
            return @in.GetFilePointer() - sliceOffset;
        }

        public override void Seek(long pos)
        {
            @in.Seek(sliceOffset + pos);
        }

        public override long Length()
        {
            return sliceLength;
        }

        public override IndexInput Slice(string sliceDescription, long offset, long length)
        {
            return Slice(sliceDescription, offset, length, context);
        }

        public override IndexInput Slice(string sliceDescription, long offset, long length, Lucene.Store.IOContext context)
        {
            if ((length | offset) < 0 || length > sliceLength - offset)
            {
                throw new ArgumentException();
            }

            IndexInput clone = @in.Clone();
            clone.Seek(sliceOffset + offset);
            return new SerializedIOCountingIndexInput(pclass, clone, context, sliceOffset + offset, length);
        }

        public override IndexInput Clone()
        {
            IndexInput clone = @in.Clone();
            return new SerializedIOCountingIndexInput(pclass, clone, context, sliceOffset, sliceLength);
        }

        public override Optional<bool> IsLoaded()
        {
            return @in.IsLoaded();
        }

        private readonly SerialIOCountingDirectory pclass;
    }
}