using Lucene.Index;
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

namespace Lucene.Tests.Index;
public class AssertingDirectoryReader : FilterDirectoryReader
{
    internal class AssertingSubReaderWrapper : Lucene.Index.FilterDirectoryReader.SubReaderWrapper
    {
        public override LeafReader Wrap(LeafReader reader)
        {
            return new AssertingLeafReader(reader);
        }
    }

    public AssertingDirectoryReader(Lucene.Index.DirectoryReader @in) : base(@in, new AssertingSubReaderWrapper())
    {
    }

    protected override Lucene.Index.DirectoryReader DoWrapDirectoryReader(Lucene.Index.DirectoryReader @in)
    {
        return new AssertingDirectoryReader(@in);
    }

    public override CacheHelper GetReaderCacheHelper()
    {
        return @in.GetReaderCacheHelper();
    }
}