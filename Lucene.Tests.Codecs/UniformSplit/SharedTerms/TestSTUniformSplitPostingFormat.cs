using Lucene.Tests.Codecs.UniformSplit.SharedTerms;

namespace Lucene.Codecs.UniformSplit.SharedTerms;

public class TestSTUniformSplitPostingFormat : TestUniformSplitPostingFormat
{
    protected override PostingsFormat GetPostingsFormat()
    {
        return checkEncoding ? new STUniformSplitRot13PostingsFormat() : new STUniformSplitPostingsFormat(UniformSplitTermsWriter.DefaultTargetNumBlockLines, UniformSplitTermsWriter.DefaultDeltaNumLines, null, null, Random().NextBoolean());
    }
}
