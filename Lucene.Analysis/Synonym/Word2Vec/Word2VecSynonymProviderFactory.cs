using System.Collections.Concurrent;
using Lucene.Util;

namespace Lucene.Analysis.Synonym.Word2Vec;

public class Word2VecSynonymProviderFactory
{
    public enum Word2VecSupportedFormats
    {
        DL4J
    }

    private static readonly IDictionary<string, Word2VecSynonymProvider> word2vecSynonymProviders = new ConcurrentDictionary<string, Word2VecSynonymProvider>();
    public static Word2VecSynonymProvider GetSynonymProvider(ResourceLoader loader, string modelFileName, Word2VecSupportedFormats format)
    {
        word2vecSynonymProviders.TryGetValue(modelFileName, out Word2VecSynonymProvider? synonymProvider);
        if (synonymProvider == null)
        {
            using (System.IO.Stream stream = loader.OpenResource(modelFileName))
            {
                using (Dl4jModelReader reader = GetModelReader(format, stream))
                {
                    synonymProvider = new Word2VecSynonymProvider(reader.Read());
                }
            }

            word2vecSynonymProviders.Put(modelFileName, synonymProvider);
        }

        return synonymProvider;
    }

    private static Dl4jModelReader GetModelReader(Word2VecSupportedFormats format, System.IO.Stream stream)
    {
        switch (format)
        {
            case Word2VecSupportedFormats.DL4J:
                return new Dl4jModelReader(stream);
        }

        return null;
    }
}
