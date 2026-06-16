using Lucene.Codecs;
using Lucene.Index;
using Lucene.Tests.Index;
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

namespace Lucene.Codecs.Simpletext;
public class TestSimpleTextKnnVectorsFormat : BaseKnnVectorsFormatTestCase
{
    protected override Codec GetCodec()
    {
        return new SimpleTextCodec();
    }

    protected override VectorEncoding RandomVectorEncoding()
    {
        // TODO: Should SimpleTextKnnVectorsFormat support all encodings?
        return VectorEncoding.FLOAT32;
    }

    public override void TestRandomBytes()
    {
    }

    public override void TestSortedIndexBytes()
    {
    }

    protected override bool SupportsFloatVectorFallback()
    {
        return false;
    }
}