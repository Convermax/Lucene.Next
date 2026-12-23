using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Analysis.Synonym.Word2vec;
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