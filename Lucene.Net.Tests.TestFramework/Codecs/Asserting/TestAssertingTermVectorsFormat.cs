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

namespace Org.Apache.Lucene.Tests.Codecs.Asserting;
public class TestAssertingTermVectorsFormat : BaseTermVectorsFormatTestCase
{
    private readonly Codec codec = new AssertingCodec();
    protected override Type GetReadPastLastPositionExceptionClass()
    {
        return typeof(InvalidOperationException);
    }

    protected override Codec GetCodec()
    {
        return codec;
    }
}