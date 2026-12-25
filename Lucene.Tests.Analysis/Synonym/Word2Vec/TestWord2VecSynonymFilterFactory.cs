using Lucene.Tests.Analysis;
using Lucene.Util;

namespace Lucene.Analysis.Synonym.Word2Vec;

public class TestWord2VecSynonymFilterFactory : BaseTokenStreamFactoryTestCase
{
    public static readonly string FactoryName = "Word2VecSynonym";
    private static readonly string Word2vecModelFile = "word2vec-model.zip";
    public virtual void TestInform()
    {
        IResourceLoader loader = new ClasspathResourceLoader(GetType());
        AssertTrue("loader is null and it shouldn't be", loader != null);
        Word2VecSynonymFilterFactory factory = (Word2VecSynonymFilterFactory)TokenFilterFactory(FactoryName, "model", Word2vecModelFile, "minAcceptedSimilarity", "0.7");
        Word2VecSynonymProvider synonymProvider = factory.GetSynonymProvider();
        AssertNotEquals(null, synonymProvider);
    }

    [Fact]
    public virtual void MissingRequiredArgument_shouldThrowException()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            TokenFilterFactory(FactoryName, "format", "dl4j", "minAcceptedSimilarity", "0.7", "maxSynonymsPerTerm", "10");
        });
        AssertTrue(expected.GetMessage().Contains("Configuration Error: missing parameter 'model'"));
    }

    [Fact]
    public virtual void UnsupportedModelFormat_shouldThrowException()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            TokenFilterFactory(FactoryName, "model", Word2vecModelFile, "format", "bogusValue");
        });
        AssertTrue(expected.GetMessage().Contains("Model format 'BOGUSVALUE' not supported"));
    }

    [Fact]
    public virtual void BogusArgument_shouldThrowException()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            TokenFilterFactory(FactoryName, "model", Word2vecModelFile, "bogusArg", "bogusValue");
        });
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }

    [Fact]
    public virtual void IllegalArguments_shouldThrowException()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            TokenFilterFactory(FactoryName, "model", Word2vecModelFile, "minAcceptedSimilarity", "2", "maxSynonymsPerTerm", "10");
        });
        AssertTrue(expected.GetMessage().Contains("minAcceptedSimilarity must be in the range (0, 1]. Found: 2"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            TokenFilterFactory(FactoryName, "model", Word2vecModelFile, "minAcceptedSimilarity", "0", "maxSynonymsPerTerm", "10");
        });
        AssertTrue(expected.GetMessage().Contains("minAcceptedSimilarity must be in the range (0, 1]. Found: 0"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            TokenFilterFactory(FactoryName, "model", Word2vecModelFile, "minAcceptedSimilarity", "0.7", "maxSynonymsPerTerm", "-1");
        });
        AssertTrue(expected.GetMessage().Contains("maxSynonymsPerTerm must be a positive integer greater than 0. Found: -1"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            TokenFilterFactory(FactoryName, "model", Word2vecModelFile, "minAcceptedSimilarity", "0.7", "maxSynonymsPerTerm", "0");
        });
        AssertTrue(expected.GetMessage().Contains("maxSynonymsPerTerm must be a positive integer greater than 0. Found: 0"));
    }
}
