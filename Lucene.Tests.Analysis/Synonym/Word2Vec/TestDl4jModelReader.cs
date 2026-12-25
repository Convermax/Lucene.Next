using System.Text;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Analysis.Synonym.Word2Vec;

public class TestDl4jModelReader : LuceneTestCase
{
    private static readonly string ModelFile = "word2vec-model.zip";
    private static readonly string ModelEmptyFile = "word2vec-empty-model.zip";
    private static readonly string CorruptedVectorDimensionModelFile = "word2vec-corrupted-vector-dimension-model.zip";
    internal Stream stream = typeof(TestDl4jModelReader).GetResourceAsStream(ModelFile);
    internal Dl4jModelReader unit;
    public TestDl4jModelReader()
    {
        unit = new Dl4jModelReader(stream);
    }

    [Fact]
    public virtual void Read_zipFileWithMetadata_shouldReturnDictionarySize()
    {
        Word2VecModel model = unit.Read();
        long expectedDictionarySize = 235;
        AssertEquals(expectedDictionarySize, model.Count);
    }

    [Fact]
    public virtual void Read_zipFileWithMetadata_shouldReturnVectorLength()
    {
        Word2VecModel model = unit.Read();
        int expectedVectorDimension = 100;
        AssertEquals(expectedVectorDimension, model.Dimension);
    }

    [Fact]
    public virtual void Read_zipFile_shouldReturnDecodedTerm()
    {
        Word2VecModel model = unit.Read();
        BytesRef expectedDecodedFirstTerm = new BytesRef("it");
        AssertEquals(expectedDecodedFirstTerm, model.GetTermValue(0));
    }

    [Fact]
    public virtual void DecodeTerm_encodedTerm_shouldReturnDecodedTerm()
    {
        byte[] originalInput = "lucene".GetBytes(Encoding.UTF8);
        string B64encodedLuceneTerm = Convert.ToBase64String(originalInput);
        string word2vecEncodedLuceneTerm = "B64:" + B64encodedLuceneTerm;
        AssertEquals(new BytesRef("lucene"), Dl4jModelReader.DecodeB64Term(word2vecEncodedLuceneTerm));
    }

    [Fact]
    public virtual void Read_EmptyZipFile_shouldThrowException()
    {
        using (Stream stream = typeof(TestDl4jModelReader).GetResourceAsStream(ModelEmptyFile))
        {
            Dl4jModelReader unit = new Dl4jModelReader(stream);
            ExpectThrows<ArgumentException>(typeof(ArgumentException), () => unit.Read());
        }
    }

    [Fact]
    public virtual void Read_corruptedVectorDimensionModelFile_shouldThrowException()
    {
        using (Stream stream = typeof(TestDl4jModelReader).GetResourceAsStream(CorruptedVectorDimensionModelFile))
        {
            Dl4jModelReader unit = new Dl4jModelReader(stream);
            ExpectThrows<Exception>(typeof(Exception), () => unit.Read());
        }
    }
}
