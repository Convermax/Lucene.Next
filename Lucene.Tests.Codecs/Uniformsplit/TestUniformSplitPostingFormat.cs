using J2N;
using Lucene.Tests.Codecs.Uniformsplit;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Codecs.Uniformsplit;

public class TestUniformSplitPostingFormat : BasePostingsFormatTestCase
{
    protected bool checkEncoding;
    protected Codec codec;
    private bool shouldCheckDecoderWasCalled = true;
    public override void SetUp()
    {
        base.SetUp();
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

    public TestUniformSplitPostingFormat()
    {
        InitializeInner();
    }

    protected virtual void InitializeInner()
    {
        UniformSplitRot13PostingsFormat.ResetEncodingFlags();
    }

    public override void Dispose()
    {
        base.Dispose();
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
