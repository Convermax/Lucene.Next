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
    public override BytesRef BytesRef
    {
        get
        {
            BytesRef @ref = this.builder.Get();
            @ref.Bytes = ToString().GetBytes(Encoding.Unicode);
            @ref.Offset = 0;
            @ref.Length = @ref.Bytes.Length;
            return @ref;
        }
    }
}
