using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Tests.Index;
public class MismatchedDirectoryReader : FilterDirectoryReader
{
    internal class MismatchedSubReaderWrapper : Org.Apache.Lucene.Index.FilterDirectoryReader.SubReaderWrapper
    {
        internal readonly Random random;
        internal MismatchedSubReaderWrapper(Random random)
        {
            this.random = random;
        }

        public override LeafReader Wrap(LeafReader reader)
        {
            return new MismatchedLeafReader(reader, random);
        }
    }

    public MismatchedDirectoryReader(Org.Apache.Lucene.Index.DirectoryReader @in, Random random) : base(@in, new MismatchedSubReaderWrapper(random))
    {
    }

    protected override Org.Apache.Lucene.Index.DirectoryReader DoWrapDirectoryReader(Org.Apache.Lucene.Index.DirectoryReader @in)
    {
        return new AssertingDirectoryReader(@in);
    }

    public override CacheHelper GetReaderCacheHelper()
    {
        return @in.GetReaderCacheHelper();
    }
}