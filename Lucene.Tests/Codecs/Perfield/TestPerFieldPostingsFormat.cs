using J2N;
using Lucene.Tests.Index;

namespace Lucene.Codecs.Perfield;

public class TestPerFieldPostingsFormat : BasePostingsFormatTestCase
{
    protected override Codec GetCodec()
    {
        return new RandomCodec(new Random(Random().NextInt()), new HashSet<string>());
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
