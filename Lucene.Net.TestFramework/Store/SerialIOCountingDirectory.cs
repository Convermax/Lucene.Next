using Org.Apache.Lucene.Internal.Hppc;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Tests.Store;
public class SerialIOCountingDirectory : FilterDirectory
{
    // 4096 bytes per page
    private static readonly long PAGE_SHIFT = 12;
    // Assumed number of pages that are read ahead
    private static readonly int PAGE_READAHEAD = 4;
    private readonly LongAdder counter = new LongAdder();
    private readonly CloseableThreadLocal<bool> pendingFetch = new AnonymousCloseableThreadLocal();
    private sealed class AnonymousCloseableThreadLocal : CloseableThreadLocal<bool>
    {
        protected override bool InitialValue()
        {
            return false;
        }
    }

    /// <summary>
    /// Sole constructor.
    /// </summary>
    public SerialIOCountingDirectory(Org.Apache.Lucene.Store.Directory @in) : base(@in)
    {
    }

    public override void Dispose()
    {
        pendingFetch.Dispose();
        base.Dispose();
    }

    /// <summary>
    /// Return the number of I/O request performed serially.
    /// </summary>
    public virtual long Count()
    {
        return counter.Sum();
    }

    public override Org.Apache.Lucene.Store.ChecksumIndexInput OpenChecksumInput(string name)
    {
        // sequential access, count 1 for the whole file
        counter.Increment();
        return base.OpenChecksumInput(name);
    }

    public override IndexInput OpenInput(string name, Org.Apache.Lucene.Store.IOContext context)
    {
        if (context.ReadAdvice() == ReadAdvice.RANDOM_PRELOAD)
        {
            // expected to be loaded in memory, only count 1 at open time
            counter.Increment();
            return base.OpenInput(name, context);
        }

        return new SerializedIOCountingIndexInput(base.OpenInput(name, context), context.ReadAdvice());
    }

    private class SerializedIOCountingIndexInput : IndexInput
    {
        private readonly IndexInput @in;
        private readonly long sliceOffset, sliceLength;
        private readonly ReadAdvice readAdvice;
        private readonly LongHashSet pendingPages = new LongHashSet();
        private long currentPage = long.MinValue;
        public SerializedIOCountingIndexInput(IndexInput @in, ReadAdvice readAdvice) : this(@in, readAdvice, 0L, @in.Length())
        {
        }

        public SerializedIOCountingIndexInput(IndexInput @in, ReadAdvice readAdvice, long offset, long length) : base(@in.ToString())
        {
            this.@in = @in;
            this.sliceOffset = offset;
            this.sliceLength = length;
            this.readAdvice = readAdvice;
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
                if (readAdvice == ReadAdvice.RANDOM)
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

            this.pclass.pendingFetch.Set(false);
        }

        public override void Prefetch(long offset, long length)
        {
            long firstPage = (sliceOffset + offset) >> PAGE_SHIFT;
            long lastPage = (sliceOffset + offset + length - 1) >> PAGE_SHIFT;
            long readAheadUpto;
            if (readAdvice == ReadAdvice.RANDOM)
            {
                readAheadUpto = currentPage;
            }
            else
            {
                // Assume that the next few pages are always free to read thanks to read-ahead.
                readAheadUpto = currentPage + PAGE_READAHEAD;
            }

            if (firstPage >= currentPage && lastPage <= readAheadUpto)
            {
            }
            else if (this.pclass.pendingFetch.Get() == false)
            {
                this.pclass.// If multiple prefetch calls are performed without a readXXX() call in-between, count a
                // single increment as these I/O requests can be performed in parallel.
                counter.Increment();
                pendingPages.Clear();
                this.pclass.pendingFetch.Set(true);
            }

            for (long page = firstPage; page <= lastPage; ++page)
            {
                pendingPages.Add(page);
            }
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
            return Slice(sliceDescription, offset, length, readAdvice);
        }

        public override IndexInput Slice(string sliceDescription, long offset, long length, ReadAdvice readAdvice)
        {
            if (offset < 0 || offset + length > sliceLength)
            {
                throw new ArgumentException();
            }

            IndexInput clone = @in.Clone();
            clone.Seek(sliceOffset + offset);
            return new SerializedIOCountingIndexInput(clone, readAdvice, sliceOffset + offset, length);
        }

        public override IndexInput Clone()
        {
            IndexInput clone = @in.Clone();
            return new SerializedIOCountingIndexInput(clone, readAdvice, sliceOffset, sliceLength);
        }

        private readonly SerialIOCountingDirectory pclass;
    }
}