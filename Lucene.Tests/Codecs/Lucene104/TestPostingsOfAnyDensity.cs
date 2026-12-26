using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Codecs.Lucene104;

/// <summary>
/// Our own: the postings reader takes ways that Java does not have, by how dense a list is and by where the bytes come from. Whatever way, and in whatever
/// order it is asked, it has to give the documents and frequencies that were written.
/// </summary>
public class TestPostingsOfAnyDensity : LuceneTestCase
{
    // of how many documents one has the word
    private static readonly double[] Gaps = [1, 1.01, 1.5, 3, 5, 6, 9, 15, 30, 70, 400, 9000];

    public virtual void TestMapped()
    {
        Check(new MMapDirectory(CreateTempDir("mapped")));
    }

    public virtual void TestMappedInPieces()
    {
        Check(new MMapDirectory(CreateTempDir("pieces"), FSLockFactory.Default, 1 << TestUtil.NextInt(Random(), 10, 16)));
    }

    public virtual void TestRead()
    {
        Check(new NIOFSDirectory(CreateTempDir("read")));
    }

    private static void Check(Directory directory)
    {
        using Directory dir = directory;
        int maxDoc = AtLeast(20_000);
        int[][] freqs = new int[Gaps.Length][];
        for (int w = 0; w < Gaps.Length; w++)
        {
            freqs[w] = new int[maxDoc];
            // stretches of another density in between
            for (int doc = 0; doc < maxDoc; doc++)
            {
                double gap = doc / 3000 % 4 == 3 ? Gaps[(w + 5) % Gaps.Length] : Gaps[w];
                if (Random().NextDouble() * gap < 1)
                    freqs[w][doc] = Random().NextInt(1000) == 0 ? 1 + Random().NextInt(300) : 1 + Random().NextInt(2);
            }
        }

        using (IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())) { Codec = TestUtil.GetDefaultCodec(), MergePolicy = new LogDocMergePolicy() }))
        {
            foreach (IndexOptions options in new[] { IndexOptions.Docs, IndexOptions.DocsAndFreqs, IndexOptions.DocsAndFreqsAndPositions })
            {
                // one after the other, so that the lists of a field lie together
            }

            FieldType docs = Type(IndexOptions.Docs), withFreqs = Type(IndexOptions.DocsAndFreqs), withPositions = Type(IndexOptions.DocsAndFreqsAndPositions);
            for (int doc = 0; doc < maxDoc; doc++)
            {
                List<string> words = [];
                for (int w = 0; w < Gaps.Length; w++)
                {
                    for (int i = 0; i < freqs[w][doc]; i++)
                        words.Add("w" + w);
                }

                string text = string.Join(' ', words);
                Document document = new Document();
                document.Add(new Field("docs", text, docs));
                document.Add(new Field("freqs", text, withFreqs));
                document.Add(new Field("positions", text, withPositions));
                writer.AddDocument(document);
            }

            writer.ForceMerge(1);
        }

        using DirectoryReader reader = DirectoryReader.Open(dir);
        LeafReader leaf = GetOnlyLeafReader(reader);
        PostingsEnum reuse = null;
        for (int round = 0; round < 3; round++)
        {
            foreach (string field in new[] { "docs", "freqs", "positions" })
            {
                for (int w = 0; w < Gaps.Length; w++)
                {
                    TermsEnum terms = leaf.GetTerms(field).GetIterator();
                    if (!terms.SeekExact(new BytesRef("w" + w)))
                        continue;
                    int[] expected = freqs[w];
                    int flags = field == "docs" || Random().NextBoolean() ? PostingsEnum.None : field == "freqs" || Random().NextBoolean() ? PostingsEnum.Freqs : PostingsEnum.Positions;
                    IntoBitSet(reuse = terms.GetPostings(reuse, flags), expected);
                    Walk(reuse = terms.GetPostings(reuse, flags), expected, flags);
                    Intersect(reuse = terms.GetPostings(reuse, flags), expected, flags);
                    if (flags != PostingsEnum.None)
                    {
                        Intersect(terms.GetImpacts(PostingsEnum.Freqs), expected, PostingsEnum.Freqs);
                        NextPostings(reuse = terms.GetPostings(reuse, PostingsEnum.Freqs), expected);
                        Walk(terms.GetImpacts(PostingsEnum.Freqs), expected, PostingsEnum.Freqs);
                        NextPostings(terms.GetImpacts(PostingsEnum.Freqs), expected);
                    }
                }
            }
        }
    }

    private static FieldType Type(IndexOptions options)
    {
        FieldType type = new FieldType();
        type.IsTokenized = true;
        type.IndexOptions = options;
        type.OmitNorms = true;
        type.Freeze();
        return type;
    }

    private static int Next(int[] freqs, int from)
    {
        while (from < freqs.Length && freqs[from] == 0)
            from++;
        return from < freqs.Length ? from : DocIdSetIterator.NoMoreDocs;
    }

    // step by step, in jumps of all lengths, and with a look ahead now and then
    private static void Walk(PostingsEnum postings, int[] freqs, int flags)
    {
        int jump = 1 << TestUtil.NextInt(Random(), 0, 13);
        for (int doc = -1; doc != DocIdSetIterator.NoMoreDocs;)
        {
            int target = Random().NextInt(3) == 0 ? doc + 1 : Math.Min(freqs.Length, doc + 1 + Random().NextInt(jump));
            if (postings is ImpactsEnum impacts && Random().NextInt(3) == 0)
                impacts.AdvanceShallow(target);
            int expected = Next(freqs, target);
            AssertEquals(expected, doc = target == doc + 1 && Random().NextBoolean() ? postings.NextDoc() : postings.Advance(target));
            AssertEquals(expected, postings.DocID);
            if (flags != PostingsEnum.None && doc != DocIdSetIterator.NoMoreDocs && Random().NextInt(4) != 0)
                AssertEquals("document " + doc, freqs[doc], postings.Freq);
        }
    }

    private static void IntoBitSet(PostingsEnum postings, int[] freqs)
    {
        int doc = postings.NextDoc();
        while (doc != DocIdSetIterator.NoMoreDocs)
        {
            // sometimes a few are walked over before
            for (int i = Random().NextInt(3) == 0 ? Random().NextInt(5) : 0; i > 0 && doc != DocIdSetIterator.NoMoreDocs; i--)
                doc = postings.NextDoc();
            if (doc == DocIdSetIterator.NoMoreDocs)
                break;
            int window = 1 << TestUtil.NextInt(Random(), 3, 14), offset = Math.Max(0, doc - Random().NextInt(200)), upTo = Math.Min(freqs.Length, doc + 1 + Random().NextInt(window));
            FixedBitSet found = new FixedBitSet(upTo - offset + Random().NextInt(100));
            // what is there already has to stay
            FixedBitSet before = new FixedBitSet(found.Length);
            for (int i = 0; i < 5; i++)
                before.Set(Random().NextInt(before.Length));
            found.Or(before);
            postings.IntoBitSet(upTo, found, offset);
            for (int i = 0; i < found.Length; i++)
                AssertEquals("document " + (offset + i), before[i] || offset + i >= doc && offset + i < upTo && freqs[offset + i] > 0, found[i]);
            AssertEquals(Next(freqs, upTo), doc = postings.DocID);
        }
    }

    // lists of documents, close together or far apart, some of which are in the postings
    private static void Intersect(PostingsEnum postings, int[] freqs, int flags)
    {
        Lucene104PostingsReader.BlockPostingsEnum block = (Lucene104PostingsReader.BlockPostingsEnum)postings;
        int gap = 1 << TestUtil.NextInt(Random(), 0, 11);
        int[] docs = new int[TestUtil.NextInt(Random(), 1, 600)], places = new int[docs.Length], found = new int[docs.Length];
        for (int doc = 0; doc < freqs.Length;)
        {
            if (Random().NextInt(4) == 0 && postings.DocID < doc)
                postings.Advance(doc);
            else if (Random().NextInt(4) == 0 && postings is ImpactsEnum impacts && postings.DocID < doc)
                impacts.AdvanceShallow(doc);
            int size = 0;
            for (; size < docs.Length && doc < freqs.Length; doc += 1 + Random().NextInt(gap))
                docs[size++] = doc;
            int count = block.Intersect(docs, size, places, found), k = 0;
            for (int i = 0; i < size; i++)
            {
                if (freqs[docs[i]] == 0)
                    continue;
                AssertTrue("document " + docs[i], k < count);
                AssertEquals("document " + docs[i], i, places[k]);
                AssertEquals("document " + docs[i], flags == PostingsEnum.None ? 1 : freqs[docs[i]], found[k++]);
            }

            AssertEquals(count, k);
            AssertEquals(Next(freqs, docs[size - 1]), postings.DocID);
            doc = Math.Max(doc, docs[size - 1] + 1);
        }
    }

    private static void NextPostings(PostingsEnum postings, int[] freqs)
    {
        DocAndFloatFeatureBuffer buffer = new DocAndFloatFeatureBuffer();
        int doc = postings.NextDoc();
        while (doc != DocIdSetIterator.NoMoreDocs)
        {
            int upTo = doc + 1 + Random().NextInt(1 << TestUtil.NextInt(Random(), 1, 14));
            postings.NextPostings(upTo, buffer);
            AssertTrue(buffer.Size > 0);
            for (int i = 0; i < buffer.Size; i++)
            {
                AssertEquals(doc, buffer.Docs[i]);
                AssertTrue(doc < upTo);
                AssertEquals("document " + doc, (float)freqs[doc], buffer.Features[i], 0F);
                doc = Next(freqs, doc + 1);
            }

            AssertEquals(doc, postings.DocID);
        }
    }
}
