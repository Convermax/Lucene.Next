using System.Text;
using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Tests.Analysis;

public class MockUTF16TermAttributeImpl : CharTermAttribute
{
    /// <summary>
    /// Factory that returns an instance of this class for CharTermAttribute
    /// </summary>
    public static readonly AttributeFactory Utf16TermAttributeFactory = AttributeFactory.GetStaticImplementation<MockUTF16TermAttributeImpl>(AttributeFactory.DefaultAttributeFactory, typeof(MockUTF16TermAttributeImpl));
    public override BytesRef GetBytesRef()
    {
        BytesRef @ref = this.builder.Get();
        @ref.bytes = ToString().GetBytes(Encoding.Unicode);
        @ref.offset = 0;
        @ref.length = @ref.bytes.Length;
        return @ref;
    }
}
