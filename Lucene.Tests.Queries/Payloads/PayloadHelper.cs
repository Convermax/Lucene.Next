using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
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

namespace Lucene.Queries.Payloads;
public class PayloadHelper
{
    private byte[] payloadField = new byte[]
    {
        1
    };
    private byte[] payloadMultiField1 = new byte[]
    {
        2
    };
    private byte[] payloadMultiField2 = new byte[]
    {
        4
    };
    public static readonly string NO_PAYLOAD_FIELD = "noPayloadField";
    public static readonly string MULTI_FIELD = "multiField";
    public static readonly string FIELD = "field";
    public IndexReader reader;
    public sealed class PayloadAnalyzer : Analyzer
    {
        public PayloadAnalyzer(PayloadHelper pclass) : base(PER_FIELD_REUSE_STRATEGY)
        {
            this.pclass = pclass;
        }

        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer result = new MockTokenizer(MockTokenizer.SIMPLE, true);
            return new TokenStreamComponents(result, new PayloadFilter(pclass, result, fieldName));
        }
        private readonly PayloadHelper pclass;
    }

    public sealed class PayloadFilter : TokenFilter
    {
        private readonly string fieldName;
        private int numSeen = 0;
        private readonly PayloadAttribute payloadAtt;
        public PayloadFilter(PayloadHelper pclass, TokenStream input, string fieldName) : base(input)
        {
            this.pclass = pclass;
            this.fieldName = fieldName;
            payloadAtt = AddAttribute<PayloadAttribute>(typeof(PayloadAttribute));
        }

        public override bool IncrementToken()
        {
            if (input.IncrementToken())
            {
                if (fieldName.Equals(FIELD))
                {
                    payloadAtt.SetPayload(new BytesRef(this.pclass.payloadField));
                }
                else if (fieldName.Equals(MULTI_FIELD))
                {
                    if (numSeen % 2 == 0)
                    {
                        payloadAtt.SetPayload(new BytesRef(this.pclass.payloadMultiField1));
                    }
                    else
                    {
                        payloadAtt.SetPayload(new BytesRef(this.pclass.payloadMultiField2));
                    }

                    numSeen++;
                }

                return true;
            }

            return false;
        }

        public override void Reset()
        {
            base.Reset();
            this.numSeen = 0;
        }

        private readonly PayloadHelper pclass;
    }

    /// <summary>
    /// Sets up a RAM-resident Directory, and adds documents (using English.intToEnglish()) with two
    /// fields: field and multiField and analyzes them using the PayloadAnalyzer
    /// </summary>
    /// <param name = "similarity">The Similarity class to use in the Searcher</param>
    /// <param name = "numDocs">The num docs to add</param>
    /// <returns>An IndexSearcher</returns>
     // TODO: randomize
    public virtual IndexSearcher SetUp(Random random, Similarity similarity, int numDocs)
    {
        Lucene.Store.Directory directory = new MockDirectoryWrapper(random, new ByteBuffersDirectory());
        PayloadAnalyzer analyzer = new PayloadAnalyzer(this);
        // TODO randomize this
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, new Lucene.Index.IndexWriterConfig(analyzer).SetSimilarity(similarity));
        // writer.infoStream = System.out;
        for (int i = 0; i < numDocs; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new TextField(FIELD, English.IntToEnglish(i), Field.Store.YES));
            doc.Add(new TextField(MULTI_FIELD, English.IntToEnglish(i) + "  " + English.IntToEnglish(i), Field.Store.YES));
            doc.Add(new TextField(NO_PAYLOAD_FIELD, English.IntToEnglish(i), Field.Store.YES));
            writer.AddDocument(doc);
        }

        writer.ForceMerge(1);
        reader = DirectoryReader.Open(writer);
        writer.Dispose();
        IndexSearcher searcher = LuceneTestCase.NewSearcher(LuceneTestCase.GetOnlyLeafReader(reader));
        searcher.SetSimilarity(similarity);
        return searcher;
    }

    public virtual void TearDown()
    {
        reader.Dispose();
    }
}