using Lucene.Tests.Codecs.UniformSplit.SharedTerms;

namespace Lucene.Codecs.UniformSplit.SharedTerms;

public class TestSTUniformSplitPostingFormat : TestUniformSplitPostingFormat
{
    protected override PostingsFormat GetPostingsFormat()
    {
        return checkEncoding ? new STUniformSplitRot13PostingsFormat() : new STUniformSplitPostingsFormat(UniformSplitTermsWriter.DEFAULT_TARGET_NUM_BLOCK_LINES, UniformSplitTermsWriter.DEFAULT_DELTA_NUM_LINES, null, null, Random().NextBoolean());
    }
}
