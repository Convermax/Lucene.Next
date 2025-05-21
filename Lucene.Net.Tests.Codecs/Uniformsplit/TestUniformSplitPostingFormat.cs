using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Tests.Codecs.Uniformsplit;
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

namespace Org.Apache.Lucene.Codecs.Uniformsplit;
public class TestUniformSplitPostingFormat : BasePostingsFormatTestCase
{
    protected readonly bool checkEncoding;
    protected readonly Codec codec;
    private bool shouldCheckDecoderWasCalled = true;
    public TestUniformSplitPostingFormat()
    {
        checkEncoding = Random().NextBoolean();
        codec = TestUtil.AlwaysPostingsFormat(GetPostingsFormat());
    }

    protected virtual PostingsFormat GetPostingsFormat()
    {
        return checkEncoding ? new UniformSplitRot13PostingsFormat() : new UniformSplitPostingsFormat(UniformSplitTermsWriter.DEFAULT_TARGET_NUM_BLOCK_LINES, UniformSplitTermsWriter.DEFAULT_DELTA_NUM_LINES, null, null, Random().NextBoolean());
    }

    protected override Codec GetCodec()
    {
        return codec;
    }

    public virtual void Initialize()
    {
        InitializeInner();
    }

    protected virtual void InitializeInner()
    {
        UniformSplitRot13PostingsFormat.ResetEncodingFlags();
    }

    public virtual void CheckEncodingCalled()
    {
        if (checkEncoding)
        {
            CheckEncodingCalledInner();
        }
    }

    protected virtual void CheckEncodingCalledInner()
    {
        AssertTrue(UniformSplitRot13PostingsFormat.blocksEncoded);
        AssertTrue(UniformSplitRot13PostingsFormat.fieldsMetadataEncoded);
        AssertTrue(UniformSplitRot13PostingsFormat.dictionaryEncoded);
        if (shouldCheckDecoderWasCalled)
        {
            AssertTrue(UniformSplitRot13PostingsFormat.decoderCalled);
        }
    }

    public override void TestRandomExceptions()
    {
        shouldCheckDecoderWasCalled = false;
        base.TestRandomExceptions();
    }
}