using static Lucene.Codecs.Lucene99.Lucene99HnswVectorsFormat;
using Lucene.Codecs;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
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

namespace Lucene.Codecs.Lucene99;
public class TestLucene99HnswVectorsFormatV0 : BaseKnnVectorsFormatTestCase
{
    protected override Codec GetCodec()
    {
        return TestUtil.AlwaysKnnVectorsFormat(new Lucene99HnswVectorsFormat(DEFAULT_MAX_CONN, DEFAULT_BEAM_WIDTH, DEFAULT_NUM_MERGE_WORKER, null, 0));
    }

    protected override bool SupportsFloatVectorFallback()
    {
        return false;
    }
}