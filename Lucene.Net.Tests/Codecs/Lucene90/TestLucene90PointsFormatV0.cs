using Lucene.Codecs;
using Lucene.Tests.Codecs.Asserting;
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

namespace Lucene.Codecs.Lucene90;
public class TestLucene90PointsFormatV0 : BasePointsFormatTestCase
{
    protected override Codec GetCodec()
    {
        return new AnonymousAssertingCodec();
    }

    private sealed class AnonymousAssertingCodec : AssertingCodec
    {
        public override PointsFormat PointsFormat()
        {
            return new Lucene90PointsFormat(Lucene90PointsFormat.VERSION_START);
        }
    }
}