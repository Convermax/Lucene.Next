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
using static System.MatcherAssert.Matchers;

namespace Lucene.Tests.Store;
public class TestSerializedIOCountingDirectory : BaseDirectoryTestCase
{
    protected override Lucene.Store.Directory GetDirectory(System.IO.FileSystemInfo path)
    {
        return new SerialIOCountingDirectory(NewDirectory());
    }

    public virtual void TestSequentialReads()
    {
        using (SerialIOCountingDirectory dir = new SerialIOCountingDirectory(NewDirectory()))
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("test", IOContext.DEFAULT))
            {
                for (int i = 0; i < 10; ++i)
                {
                    @out.WriteBytes(new byte[4096], 4096);
                }
            }

            using (IndexInput @in = dir.OpenInput("test", IOContext.DEFAULT.WithHints(DataAccessHint.SEQUENTIAL)))
            {
                @in.ReadByte();
                long count = dir.Count();
                while (@in.GetFilePointer() < @in.Length())
                {
                    @in.ReadByte();
                }

                // Sequential reads are free with the normal advice
                AssertThat(dir.Count(), EqualTo(count));
            }

            using (IndexInput @in = dir.OpenInput("test", IOContext.DEFAULT.WithHints(DataAccessHint.RANDOM)))
            {
                @in.ReadByte();
                long count = dir.Count();
                while (@in.GetFilePointer() < @in.Length())
                {
                    @in.ReadByte();
                }

                // But not with the random advice
                AssertThat(dir.Count(), Not(EqualTo(count)));
            }
        }
    }

    public virtual void TestParallelReads()
    {
        using (SerialIOCountingDirectory dir = new SerialIOCountingDirectory(NewDirectory()))
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("test", IOContext.DEFAULT))
            {
                for (int i = 0; i < 10; ++i)
                {
                    @out.WriteBytes(new byte[4096], 4096);
                }
            }

            using (IndexInput @in = dir.OpenInput("test", IOContext.DEFAULT.WithHints(DataAccessHint.RANDOM)))
            {
                long count = dir.Count();
                // count is incremented on the first prefetch
                @in.Prefetch(5000, 1);
                AssertEquals(count + 1, dir.Count());
                count = dir.Count();
                // but not on the second one since it can be performed in parallel
                @in.Prefetch(10000, 1);
                AssertEquals(count, dir.Count());
                // and reading from a prefetched page doesn't increment the counter
                @in.Seek(5000);
                @in.ReadByte();
                AssertEquals(count, dir.Count());
                @in.Seek(10000);
                @in.ReadByte();
                AssertEquals(count, dir.Count());
                // reading data on a page that was not prefetched increments the counter
                @in.Seek(15000);
                @in.ReadByte();
                AssertEquals(count + 1, dir.Count());
            }
        }
    }
}