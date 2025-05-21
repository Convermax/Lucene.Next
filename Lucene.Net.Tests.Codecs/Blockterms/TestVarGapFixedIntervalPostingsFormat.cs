using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Tests.Codecs.Blockterms;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Codecs.Blockterms;
public class TestVarGapFixedIntervalPostingsFormat : BasePostingsFormatTestCase
{
    private readonly Codec codec = TestUtil.AlwaysPostingsFormat(new LuceneVarGapDocFreqInterval(TestUtil.NextInt(Random(), 1, 100), TestUtil.NextInt(Random(), 1, 1000)));
    protected override Codec GetCodec()
    {
        return codec;
    }
}