using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Uniformsplit;
using Org.Apache.Lucene.Tests.Codecs.Uniformsplit.Sharedterms;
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

namespace Org.Apache.Lucene.Codecs.Uniformsplit.Sharedterms;
public class TestSTUniformSplitPostingFormat : TestUniformSplitPostingFormat
{
    protected override PostingsFormat GetPostingsFormat()
    {
        return checkEncoding ? new STUniformSplitRot13PostingsFormat() : new STUniformSplitPostingsFormat(UniformSplitTermsWriter.DEFAULT_TARGET_NUM_BLOCK_LINES, UniformSplitTermsWriter.DEFAULT_DELTA_NUM_LINES, null, null, Random().NextBoolean());
    }
}