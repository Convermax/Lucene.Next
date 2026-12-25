using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Util;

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
    public static readonly string NoPayloadField = "noPayloadField";
    public static readonly string MultiField = "multiField";
    public static readonly string FieldName = "field";
    public IndexReader reader;
    public sealed class PayloadAnalyzer : Analyzer
    {
        public PayloadAnalyzer(PayloadHelper pclass) : base(PerFieldReuseStrategy)
        {
            this.pclass = pclass;
        }

        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer result = new MockTokenizer(MockTokenizer.Simple, true);
            return new TokenStreamComponents(result, new PayloadFilter(pclass, result, fieldName));
        }

        private readonly PayloadHelper pclass;
    }

    public sealed class PayloadFilter : TokenFilter
    {
        private readonly string fieldName;
        private int numSeen = 0;
        private readonly IPayloadAttribute payloadAtt;
        public PayloadFilter(PayloadHelper pclass, TokenStream input, string fieldName) : base(input)
        {
            this.pclass = pclass;
            this.fieldName = fieldName;
            payloadAtt = AddAttribute<IPayloadAttribute>(typeof(IPayloadAttribute));
        }

        public override bool IncrementToken()
        {
            if (input.IncrementToken())
            {
                if (fieldName.Equals(FieldName))
                {
                    payloadAtt.SetPayload(new BytesRef(this.pclass.payloadField));
                }
                else if (fieldName.Equals(MultiField))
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
        Directory directory = new MockDirectoryWrapper(random, new ByteBuffersDirectory());
        PayloadAnalyzer analyzer = new PayloadAnalyzer(this);
        // TODO randomize this
        IndexWriter writer = new IndexWriter(directory, new IndexWriterConfig(analyzer).SetSimilarity(similarity));
        // writer.infoStream = System.out;
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            doc.Add(new TextField(FieldName, English.IntToEnglish(i), Field.Store.Yes));
            doc.Add(new TextField(MultiField, English.IntToEnglish(i) + "  " + English.IntToEnglish(i), Field.Store.Yes));
            doc.Add(new TextField(NoPayloadField, English.IntToEnglish(i), Field.Store.Yes));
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
