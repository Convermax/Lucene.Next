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

namespace Org.Apache.Lucene.Codecs.Simpletext;
public class TestSimpleTextTermVectorsFormat : BaseTermVectorsFormatTestCase
{
    protected override Type GetReadPastLastPositionExceptionClass()
    {
        return typeof(InvalidOperationException);
    }

    protected override Codec GetCodec()
    {
        return new SimpleTextCodec();
    }
}