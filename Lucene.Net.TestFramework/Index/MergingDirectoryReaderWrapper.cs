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
public sealed class MergingDirectoryReaderWrapper : FilterDirectoryReader
{
    /// <summary>
    /// Wrap the given directory.
    /// </summary>
    public MergingDirectoryReaderWrapper(Lucene.Index.DirectoryReader @in) : base(@in, new AnonymousLuceneIndexFilterDirectoryReaderSubReaderWrapper())
    {
    }

    private sealed class AnonymousLuceneIndexFilterDirectoryReaderSubReaderWrapper : Lucene.Index.FilterDirectoryReader.SubReaderWrapper
    {
        public override LeafReader Wrap(LeafReader reader)
        {
            return new MergingCodecReader((CodecReader)(reader));
        }
    }

    protected override Lucene.Index.DirectoryReader DoWrapDirectoryReader(Lucene.Index.DirectoryReader @in)
    {
        return new MergingDirectoryReaderWrapper(@in);
    }

    public override CacheHelper GetReaderCacheHelper()
    {
        // doesn't change the content: can delegate
        return @in.GetReaderCacheHelper();
    }
}