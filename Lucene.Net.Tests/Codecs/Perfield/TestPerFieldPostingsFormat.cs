using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Tests.Index;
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

namespace Org.Apache.Lucene.Codecs.Perfield;
public class TestPerFieldPostingsFormat : BasePostingsFormatTestCase
{
    protected override Codec GetCodec()
    {
        return new RandomCodec(new Random(Random().NextLong()), Collections.EmptySet());
    }

    public override void TestMergeStability()
    {
        AssumeTrue("The MockRandom PF randomizes content on the fly, so we can't check it", false);
    }

    public override void TestPostingsEnumReuse()
    {
        AssumeTrue("The MockRandom PF randomizes content on the fly, so we can't check it", false);
    }
}