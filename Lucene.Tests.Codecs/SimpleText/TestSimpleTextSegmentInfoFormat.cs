using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Util;

namespace Lucene.Codecs.SimpleText;

public class TestSimpleTextSegmentInfoFormat : BaseSegmentInfoFormatTestCase
{
    private readonly Codec codec = new SimpleTextCodec();
    protected override Version[] GetVersions()
    {
        return new Version[]
        {
            Version.LATEST
        };
    }

    protected override Codec GetCodec()
    {
        return codec;
    }

    public virtual void TestFileIsUTF8()
    {
        Directory dir = NewDirectory();
        Codec codec = GetCodec();
        byte[] id = StringHelper.RandomId();
        SegmentInfo info = new SegmentInfo(dir, GetVersions()[0], GetVersions()[0], "_123", 1, false, false, codec, Collections.EmptyMap<string, string>(), id, Collections.EmptyMap<string, string>(), null);
        info.SetFiles(Collections.EmptySet<string>());
        codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
        string segFileName = IndexFileNames.SegmentFileName("_123", "", SimpleTextSegmentInfoFormat.SI_EXTENSION);
        using (ChecksumIndexInput input = dir.OpenChecksumInput(segFileName))
        {
            long length = input.Length();
            if (length > 5000)
            {
                // Avoid allocating a huge array if the length is wrong
                Fail("SegmentInfos should not be this large");
            }

            byte[] bytes = new byte[(int)(length)];
            BytesRef bytesRef = new BytesRef(bytes);
            // If the following are equal, it means the bytes were not well-formed UTF8.
            AssertNotEquals(bytesRef.ToString(), Term.ToString(bytesRef));
        }

        dir.Dispose();
    }
}
