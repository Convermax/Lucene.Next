using System.Collections.Concurrent;
using Lucene.Util;

namespace Lucene.Analysis.Synonym.Word2Vec;

/// <summary>
/// Supply Word2Vec Word2VecSynonymProvider cache avoiding that multiple instances of
/// Word2VecSynonymFilterFactory will instantiate multiple instances of the same SynonymProvider.
/// Assumes synonymProvider implementations are thread-safe.
/// </summary>
public class Word2VecSynonymProviderFactory
{
    internal enum Word2VecSupportedFormats
    {
        Dl4j
    }

    private static readonly IDictionary<string, Word2VecSynonymProvider> word2vecSynonymProviders = new ConcurrentDictionary<string, Word2VecSynonymProvider>();
    internal static Word2VecSynonymProvider GetSynonymProvider(IResourceLoader loader, string modelFileName, Word2VecSupportedFormats format)
    {
        word2vecSynonymProviders.TryGetValue(modelFileName, out Word2VecSynonymProvider? synonymProvider);
        if (synonymProvider == null)
        {
            using (Stream stream = loader.OpenResource(modelFileName))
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

    private static Dl4jModelReader GetModelReader(Word2VecSupportedFormats format, Stream stream)
    {
        switch (format)
        {
            case Word2VecSupportedFormats.Dl4j:
                return new Dl4jModelReader(stream);
        }

        return null;
    }
}
