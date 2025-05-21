using Org.Apache.Lucene.Codecs.Lucene90;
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

namespace Org.Apache.Lucene.Codecs.Compressing;
public class TestLZ4WithPresetDictCompressionMode : AbstractTestCompressionMode
{
    public override void SetUp()
    {
        base.SetUp();
        mode = new LZ4WithPresetDictCompressionMode();
    }
}