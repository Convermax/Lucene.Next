using System.Text;
using J2N.Text;
using Lucene.Analysis.Tokenattributes;
using Lucene.Util;

namespace Lucene.Tests.Analysis;

public class MockUTF16TermAttributeImpl : CharTermAttributeImpl
{
    /// <summary>
    /// Factory that returns an instance of this class for CharTermAttribute
    /// </summary>
    public static readonly AttributeFactory UTF16_TERM_ATTRIBUTE_FACTORY = AttributeFactory.GetStaticImplementation<MockUTF16TermAttributeImpl>(AttributeFactory.DEFAULT_ATTRIBUTE_FACTORY, typeof(MockUTF16TermAttributeImpl));
    public override BytesRef GetBytesRef()
    {
        BytesRef @ref = this.builder.Get();
        @ref.bytes = ToString().GetBytes(Encoding.Unicode);
        @ref.offset = 0;
        @ref.length = @ref.bytes.Length;
        return @ref;
    }
}
