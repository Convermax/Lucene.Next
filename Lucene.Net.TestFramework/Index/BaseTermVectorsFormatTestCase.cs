using static Org.Apache.Lucene.Index.PostingsEnum;
using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Analysis.Tokenattributes;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Index.TermsEnum;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Tests.Index;
public abstract class BaseTermVectorsFormatTestCase : BaseIndexFileFormatTestCase
{
    /// <summary>
    /// A combination of term vectors options.
    /// </summary>
    protected enum Options
    {
        // NONE(false, false, false)
        NONE,
        // POSITIONS(true, false, false)
        POSITIONS,
        // OFFSETS(false, true, false)
        OFFSETS,
        // POSITIONS_AND_OFFSETS(true, true, false)
        POSITIONS_AND_OFFSETS,
        // POSITIONS_AND_PAYLOADS(true, false, true)
        POSITIONS_AND_PAYLOADS,
        // POSITIONS_AND_OFFSETS_AND_PAYLOADS(true, true, true)
        POSITIONS_AND_OFFSETS_AND_PAYLOADS
    // --------------------
    // TODO enum body members
    // final boolean positions, offsets, payloads;
    // private Options(boolean positions, boolean offsets, boolean payloads) {
    //     this.positions = positions;
    //     this.offsets = offsets;
    //     this.payloads = payloads;
    // }
    // --------------------
    }

    protected virtual HashSet<Options> ValidOptions()
    {
        return EnumSet.AllOf(typeof(Options));
    }

    protected virtual Options RandomOptions()
    {
        return RandomPicks.RandomFrom(Random(), new List(ValidOptions()));
    }

    protected virtual FieldType FieldType(Options options)
    {
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetStoreTermVectors(true);
        ft.SetStoreTermVectorPositions(options.positions);
        ft.SetStoreTermVectorOffsets(options.offsets);
        ft.SetStoreTermVectorPayloads(options.payloads);
        ft.Freeze();
        return ft;
    }

    protected override void AddRandomFields(Org.Apache.Lucene.Document.Document doc)
    {
        foreach (Options opts in ValidOptions())
        {
            FieldType ft = FieldType(opts);
            int numFields = Random().NextInt(5);
            for (int j = 0; j < numFields; ++j)
            {
                doc.Add(new Org.Apache.Lucene.Document.Field("f_" + opts, TestUtil.RandomSimpleString(Random(), 2), ft));
            }
        }
    }

    // custom impl to test cases that are forbidden by the default OffsetAttribute impl
    private class PermissiveOffsetAttributeImpl : AttributeImpl, OffsetAttribute
    {
        internal int start, end;
        public virtual int StartOffset()
        {
            return start;
        }

        public virtual int EndOffset()
        {
            return end;
        }

        public virtual void SetOffset(int startOffset, int endOffset)
        {
            // no check!
            start = startOffset;
            end = endOffset;
        }

        public override void Clear()
        {
            start = end = 0;
        }

        public override bool Equals(object other)
        {
            if (other == this)
            {
                return true;
            }

            if (other is PermissiveOffsetAttributeImpl)
            {
                PermissiveOffsetAttributeImpl o = (PermissiveOffsetAttributeImpl)(other);
                return o.start == start && o.end == end;
            }

            return false;
        }

        public override int GetHashCode()
        {
            return start + 31 * end;
        }

        public override void CopyTo(AttributeImpl target)
        {
            OffsetAttribute t = (OffsetAttribute)(target);
            t.SetOffset(start, end);
        }

        public override void ReflectWith(AttributeReflector reflector)
        {
            reflector.Reflect(typeof(OffsetAttribute), "startOffset", start);
            reflector.Reflect(typeof(OffsetAttribute), "endOffset", end);
        }
    }

    // TODO: use CannedTokenStream?
    // TODO: pull out and make top-level-utility, separate from TermVectors
    /// <summary>
    /// Produces a random TokenStream based off of provided terms.
    /// </summary>
    public class RandomTokenStream : TokenStream
    {
        internal readonly string[] terms;
        internal readonly BytesRef[] termBytes;
        internal readonly int[] positionsIncrements;
        internal readonly int[] positions;
        internal readonly int[] startOffsets, endOffsets;
        internal readonly BytesRef[] payloads;
        internal readonly Dictionary<string, int> freqs;
        internal readonly Dictionary<int, HashSet<int>> positionToTerms;
        internal readonly Dictionary<int, HashSet<int>> startOffsetToTerms;
        internal readonly CharTermAttribute termAtt;
        internal readonly PositionIncrementAttribute piAtt;
        internal readonly OffsetAttribute oAtt;
        internal readonly PayloadAttribute pAtt;
        internal int i = 0;
        public RandomTokenStream(int len, string[] sampleTerms, BytesRef[] sampleTermBytes)
        {
            terms = new string[len];
            termBytes = new BytesRef[len];
            positionsIncrements = new int[len];
            positions = new int[len];
            startOffsets = new int[len];
            endOffsets = new int[len];
            payloads = new BytesRef[len];
            for (int i = 0; i < len; ++i)
            {
                int o = Random().NextInt(sampleTerms.Length);
                terms[i] = sampleTerms[o];
                termBytes[i] = sampleTermBytes[o];
                positionsIncrements[i] = TestUtil.NextInt(Random(), i == 0 ? 1 : 0, 10);
                if (i == 0)
                {
                    startOffsets[i] = TestUtil.NextInt(Random(), 0, 1 << 16);
                }
                else
                {
                    startOffsets[i] = startOffsets[i - 1] + TestUtil.NextInt(Random(), 0, Rarely() ? 1 << 16 : 20);
                }

                endOffsets[i] = startOffsets[i] + TestUtil.NextInt(Random(), 0, Rarely() ? 1 << 10 : 20);
            }

            for (int i = 0; i < len; ++i)
            {
                if (i == 0)
                {
                    positions[i] = positionsIncrements[i] - 1;
                }
                else
                {
                    positions[i] = positions[i - 1] + positionsIncrements[i];
                }
            }

            if (Rarely())
            {
                DummyArrays.Fill(payloads, RandomPayload());
            }
            else
            {
                for (int i = 0; i < len; ++i)
                {
                    payloads[i] = RandomPayload();
                }
            }

            positionToTerms = CollectionUtil.NewHashMap(len);
            startOffsetToTerms = CollectionUtil.NewHashMap(len);
            for (int i = 0; i < len; ++i)
            {
                positionToTerms.ComputeIfAbsent(positions[i], ((k) => new HashSet(1))).Add(i);
                startOffsetToTerms.ComputeIfAbsent(startOffsets[i], ((k) => new HashSet(1))).Add(i);
            }

            freqs = new Dictionary();
            foreach (string term in terms)
            {
                freqs.Merge(term, 1, @int.Sum());
            }

            AddAttributeImpl(new PermissiveOffsetAttributeImpl());
            termAtt = AddAttribute(typeof(CharTermAttribute));
            piAtt = AddAttribute(typeof(PositionIncrementAttribute));
            oAtt = AddAttribute(typeof(OffsetAttribute));
            pAtt = AddAttribute(typeof(PayloadAttribute));
        }

        protected virtual BytesRef RandomPayload()
        {
            int len = Random().NextInt(5);
            if (len == 0)
            {
                return null;
            }

            BytesRef payload = new BytesRef(len);
            Random().NextBytes(payload.bytes);
            payload.length = len;
            return NewBytesRef(payload);
        }

        public virtual bool HasPayloads()
        {
            foreach (BytesRef payload in payloads)
            {
                if (payload != null && payload.length > 0)
                {
                    return true;
                }
            }

            return false;
        }

        public virtual string[] GetTerms()
        {
            return terms;
        }

        public virtual BytesRef[] GetTermBytes()
        {
            return termBytes;
        }

        public virtual int[] GetPositionsIncrements()
        {
            return positionsIncrements;
        }

        public virtual int[] GetStartOffsets()
        {
            return startOffsets;
        }

        public virtual int[] GetEndOffsets()
        {
            return endOffsets;
        }

        public virtual BytesRef[] GetPayloads()
        {
            return payloads;
        }

        public override void Reset()
        {
            i = 0;
            base.Reset();
        }

        public override bool IncrementToken()
        {
            if (i < terms.Length)
            {
                ClearAttributes();
                termAtt.SetLength(0).Append(terms[i]);
                piAtt.SetPositionIncrement(positionsIncrements[i]);
                oAtt.SetOffset(startOffsets[i], endOffsets[i]);
                pAtt.SetPayload(payloads[i]);
                ++i;
                return true;
            }
            else
            {
                return false;
            }
        }
    }

    /// <summary>
    /// Randomly generated document: call toDocument to index it
    /// </summary>
    protected class RandomDocument
    {
        private readonly string[] fieldNames;
        private readonly FieldType[] fieldTypes;
        private readonly RandomTokenStream[] tokenStreams;
        protected RandomDocument(int fieldCount, int maxTermCount, Options options, string[] fieldNames, string[] sampleTerms, BytesRef[] sampleTermBytes)
        {
            if (fieldCount > fieldNames.Length)
            {
                throw new ArgumentException();
            }

            this.fieldNames = new string[fieldCount];
            fieldTypes = new FieldType[fieldCount];
            tokenStreams = new RandomTokenStream[fieldCount];
            DummyArrays.Fill(fieldTypes, this.pclass.FieldType(options));
            HashSet<string> usedFileNames = new HashSet();
            for (int i = 0; i < fieldCount; ++i)
            {
                do
                {
                    this.fieldNames[i] = RandomPicks.RandomFrom(Random(), fieldNames);
                }
                while (usedFileNames.Contains(this.fieldNames[i]));
                usedFileNames.Add(this.fieldNames[i]);
                tokenStreams[i] = new RandomTokenStream(TestUtil.NextInt(Random(), 1, maxTermCount), sampleTerms, sampleTermBytes);
            }
        }

        public virtual Org.Apache.Lucene.Document.Document ToDocument()
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            for (int i = 0; i < fieldNames.Length; ++i)
            {
                doc.Add(new Org.Apache.Lucene.Document.Field(fieldNames[i], tokenStreams[i], fieldTypes[i]));
            }

            return doc;
        }

        private readonly BaseTermVectorsFormatTestCase pclass;
    }

    /// <summary>
    /// Factory for generating random documents, call newDocument to generate each one
    /// </summary>
    protected class RandomDocumentFactory
    {
        private readonly string[] fieldNames;
        private readonly string[] terms;
        private readonly BytesRef[] termBytes;
        protected RandomDocumentFactory(int distinctFieldNames, int disctinctTerms)
        {
            HashSet<string> fieldNames = new HashSet();
            while (fieldNames.Count < distinctFieldNames)
            {
                fieldNames.Add(TestUtil.RandomSimpleString(Random()));
                fieldNames.Remove("id");
            }

            this.fieldNames = fieldNames.ToArray(new string[0]);
            terms = new string[disctinctTerms];
            termBytes = new BytesRef[disctinctTerms];
            for (int i = 0; i < disctinctTerms; ++i)
            {
                terms[i] = TestUtil.RandomRealisticUnicodeString(Random());
                termBytes[i] = NewBytesRef(terms[i]);
            }
        }

        public virtual RandomDocument NewDocument(int fieldCount, int maxTermCount, Options options)
        {
            return new RandomDocument(fieldCount, maxTermCount, options, fieldNames, terms, termBytes);
        }
    }

    protected virtual void AssertEquals(RandomDocument doc, Fields fields)
    {
        // compare field names
        AssertNotNull(doc);
        AssertNotNull(fields);
        AssertEquals(doc.fieldNames.length, fields.Count);
        HashSet<string> fields1 = new HashSet();
        HashSet<string> fields2 = new HashSet();
        Collections.AddAll(fields1, doc.fieldNames);
        foreach (string field in fields)
        {
            fields2.Add(field);
        }

        AssertEquals(fields1, fields2);
        for (int i = 0; i < doc.fieldNames.length; ++i)
        {
            AssertEquals(doc.tokenStreams[i], doc.fieldTypes[i], fields.Terms(doc.fieldNames[i]));
        }
    }

    protected static bool Equals(object o1, object o2)
    {
        if (o1 == null)
        {
            return o2 == null;
        }
        else
        {
            return o1.Equals(o2);
        }
    }

    // to test reuse
    private readonly ThreadLocal<PostingsEnum> docsEnum = new ThreadLocal();
    protected virtual void AssertEquals(RandomTokenStream tk, FieldType ft, Terms terms)
    {
        AssertEquals(1, terms.GetDocCount());
        int termCount = new HashSet(Arrays.AsList(tk.terms)).Count;
        AssertEquals(termCount, terms.Count);
        AssertEquals(termCount, terms.GetSumDocFreq());
        AssertEquals(ft.StoreTermVectorPositions(), terms.HasPositions());
        AssertEquals(ft.StoreTermVectorOffsets(), terms.HasOffsets());
        AssertEquals(ft.StoreTermVectorPayloads() && tk.HasPayloads(), terms.HasPayloads());
        HashSet<BytesRef> uniqueTerms = new HashSet();
        foreach (string term in tk.freqs.KeySet())
        {
            uniqueTerms.Add(new BytesRef(term));
        }

        BytesRef[] sortedTerms = uniqueTerms.ToArray(new BytesRef[0]);
        DummyArrays.Sort(sortedTerms);
        Org.Apache.Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
        for (int i = 0; i < sortedTerms.Length; ++i)
        {
            BytesRef nextTerm = termsEnum.Next();
            AssertEquals(sortedTerms[i], nextTerm);
            AssertEquals(sortedTerms[i], termsEnum.Term());
            AssertEquals(1, termsEnum.DocFreq());
            PostingsEnum postingsEnum = termsEnum.Postings(null);
            postingsEnum = termsEnum.Postings(Random().NextBoolean() ? null : postingsEnum);
            AssertNotNull(postingsEnum);
            AssertEquals(0, postingsEnum.NextDoc());
            AssertEquals(0, postingsEnum.DocID());
            AssertEquals(tk.freqs[termsEnum.Term().Utf8ToString()], (int)(postingsEnum.Freq()));
            AssertEquals(PostingsEnum.NO_MORE_DOCS, postingsEnum.NextDoc());
            this.docsEnum.Set(postingsEnum);
            PostingsEnum docsAndPositionsEnum = termsEnum.Postings(null);
            docsAndPositionsEnum = termsEnum.Postings(Random().NextBoolean() ? null : docsAndPositionsEnum, PostingsEnum.POSITIONS);
            if (terms.HasPositions() || terms.HasOffsets())
            {
                AssertEquals(0, docsAndPositionsEnum.NextDoc());
                int freq = docsAndPositionsEnum.Freq();
                AssertEquals(tk.freqs[termsEnum.Term().Utf8ToString()], (int)(freq));
                for (int k = 0; k < freq; ++k)
                {
                    int position = docsAndPositionsEnum.NextPosition();
                    HashSet<int> indexes;
                    if (terms.HasPositions())
                    {
                        indexes = tk.positionToTerms[position];
                        AssertNotNull(indexes);
                    }
                    else
                    {
                        indexes = tk.startOffsetToTerms[docsAndPositionsEnum.StartOffset()];
                        AssertNotNull(indexes);
                    }

                    if (terms.HasPositions())
                    {
                        bool foundPosition = false;
                        foreach (int index in indexes)
                        {
                            if (tk.termBytes[index].Equals(termsEnum.Term()) && tk.positions[index] == position)
                            {
                                foundPosition = true;
                                break;
                            }
                        }

                        AssertTrue(foundPosition);
                    }

                    if (terms.HasOffsets())
                    {
                        bool foundOffset = false;
                        foreach (int index in indexes)
                        {
                            if (tk.termBytes[index].Equals(termsEnum.Term()) && tk.startOffsets[index] == docsAndPositionsEnum.StartOffset() && tk.endOffsets[index] == docsAndPositionsEnum.EndOffset())
                            {
                                foundOffset = true;
                                break;
                            }
                        }

                        AssertTrue(foundOffset);
                    }

                    if (terms.HasPayloads())
                    {
                        bool foundPayload = false;
                        foreach (int index in indexes)
                        {
                            if (tk.termBytes[index].Equals(termsEnum.Term()) && Equals(tk.payloads[index], docsAndPositionsEnum.GetPayload()))
                            {
                                foundPayload = true;
                                break;
                            }
                        }

                        AssertTrue(foundPayload);
                    }
                }

                ExpectThrows(GetReadPastLastPositionExceptionClass(), docsAndPositionsEnum.NextPosition());
                AssertEquals(PostingsEnum.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
            }

            this.docsEnum.Set(docsAndPositionsEnum);
        }

        AssertNull(termsEnum.Next());
        for (int i = 0; i < 5; ++i)
        {
            if (Random().NextBoolean())
            {
                AssertTrue(termsEnum.SeekExact(RandomPicks.RandomFrom(Random(), tk.termBytes)));
            }
            else
            {
                AssertEquals(SeekStatus.FOUND, termsEnum.SeekCeil(RandomPicks.RandomFrom(Random(), tk.termBytes)));
            }
        }
    }

    protected virtual Type GetReadPastLastPositionExceptionClass()
    {
        return typeof(InvalidOperationException);
    }

    protected virtual Org.Apache.Lucene.Document.Document AddId(Org.Apache.Lucene.Document.Document doc, string id)
    {
        doc.Add(new StringField("id", id, Store.NO));
        return doc;
    }

    protected virtual int DocID(IndexReader reader, string id)
    {
        return new IndexSearcher(reader).Search(new TermQuery(new Term("id", id)), 1).scoreDocs[0].doc;
    }

    // only one doc with vectors
    public virtual void TestRareVectors()
    {
        RandomDocumentFactory docFactory = new RandomDocumentFactory(10, 20);
        foreach (Options options in ValidOptions())
        {
            int numDocs = AtLeast(200);
            int docWithVectors = Random().NextInt(numDocs);
            Org.Apache.Lucene.Document.Document emptyDoc = new Org.Apache.Lucene.Document.Document();
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
            RandomDocument doc = docFactory.NewDocument(TestUtil.NextInt(Random(), 1, 3), 20, options);
            for (int i = 0; i < numDocs; ++i)
            {
                if (i == docWithVectors)
                {
                    writer.AddDocument(AddId(doc.ToDocument(), "42"));
                }
                else
                {
                    writer.AddDocument(emptyDoc);
                }
            }

            IndexReader reader = writer.GetReader();
            int docWithVectorsID = DocID(reader, "42");
            TermVectors termVectors = reader.TermVectors();
            for (int i = 0; i < 10; ++i)
            {
                int docID = Random().NextInt(numDocs);
                Fields fields = termVectors[docID];
                if (docID == docWithVectorsID)
                {
                    AssertEquals(doc, fields);
                }
                else
                {
                    AssertNull(fields);
                }
            }

            Fields fields = termVectors[docWithVectorsID];
            AssertEquals(doc, fields);
            reader.Dispose();
            writer.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestHighFreqs()
    {
        RandomDocumentFactory docFactory = new RandomDocumentFactory(3, 5);
        foreach (Options options in ValidOptions())
        {
            if (options == Options.NONE)
            {
                continue;
            }

            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
            RandomDocument doc = docFactory.NewDocument(TestUtil.NextInt(Random(), 1, 2), AtLeast(2000), options);
            writer.AddDocument(doc.ToDocument());
            IndexReader reader = writer.GetReader();
            AssertEquals(doc, reader.TermVectors()[0]);
            reader.Dispose();
            writer.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestLotsOfFields()
    {
        int fieldCount = TEST_NIGHTLY ? AtLeast(100) : AtLeast(10);
        RandomDocumentFactory docFactory = new RandomDocumentFactory(fieldCount, 10);
        foreach (Options options in ValidOptions())
        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
            RandomDocument doc = docFactory.NewDocument(TestUtil.NextInt(Random(), 5, fieldCount), 5, options);
            writer.AddDocument(doc.ToDocument());
            IndexReader reader = writer.GetReader();
            AssertEquals(doc, reader.TermVectors()[0]);
            reader.Dispose();
            writer.Dispose();
            dir.Dispose();
        }
    }

    // different options for the same field
    public virtual void TestMixedOptions()
    {
        int numFields = TestUtil.NextInt(Random(), 1, 3);
        RandomDocumentFactory docFactory = new RandomDocumentFactory(numFields, 10);
        foreach (Options options1 in ValidOptions())
        {
            foreach (Options options2 in ValidOptions())
            {
                if (options1 == options2)
                {
                    continue;
                }

                Org.Apache.Lucene.Store.Directory dir = NewDirectory();
                RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
                RandomDocument doc1 = docFactory.NewDocument(numFields, 20, options1);
                RandomDocument doc2 = docFactory.NewDocument(numFields, 20, options2);
                writer.AddDocument(AddId(doc1.ToDocument(), "1"));
                writer.AddDocument(AddId(doc2.ToDocument(), "2"));
                IndexReader reader = writer.GetReader();
                int doc1ID = DocID(reader, "1");
                AssertEquals(doc1, reader.TermVectors()[doc1ID]);
                int doc2ID = DocID(reader, "2");
                AssertEquals(doc2, reader.TermVectors()[doc2ID]);
                reader.Dispose();
                writer.Dispose();
                dir.Dispose();
            }
        }
    }

    public virtual void TestRandom()
    {
        RandomDocumentFactory docFactory = new RandomDocumentFactory(5, 20);
        int numDocs = AtLeast(50);
        RandomDocument[] docs = new RandomDocument[numDocs];
        for (int i = 0; i < numDocs; ++i)
        {
            docs[i] = docFactory.NewDocument(TestUtil.NextInt(Random(), 1, 3), TestUtil.NextInt(Random(), 10, 50), RandomOptions());
        }

        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        for (int i = 0; i < numDocs; ++i)
        {
            writer.AddDocument(AddId(docs[i].ToDocument(), "" + i));
        }

        IndexReader reader = writer.GetReader();
        TermVectors termVectors = reader.TermVectors();
        for (int i = 0; i < numDocs; ++i)
        {
            int docID = DocID(reader, "" + i);
            AssertEquals(docs[i], termVectors[docID]);
        }

        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    private void DoTestMerge(Sort indexSort, bool allowDeletes)
    {
        RandomDocumentFactory docFactory = new RandomDocumentFactory(5, 20);
        int numDocs = TEST_NIGHTLY ? AtLeast(100) : AtLeast(10);
        foreach (Options options in ValidOptions())
        {
            Dictionary<string, RandomDocument> docs = new Dictionary();
            for (int i = 0; i < numDocs; ++i)
            {
                docs.Put(Convert.ToString(i), docFactory.NewDocument(TestUtil.NextInt(Random(), 1, 3), AtLeast(10), options));
            }

            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            if (indexSort != null)
            {
                iwc.SetIndexSort(indexSort);
            }

            RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
            IList<string> liveDocIDs = new List();
            IList<string> ids = new List(docs.KeySet());
            Collections.Shuffle(ids, Random());
            Runnable verifyTermVectors = (() =>
            {
                try
                {
                    using (Org.Apache.Lucene.Index.DirectoryReader reader = MaybeWrapWithMergingReader(writer.GetReader()))
                    {
                        TermVectors termVectors = reader.TermVectors();
                        foreach (string id in liveDocIDs)
                        {
                            int docID = DocID(reader, id);
                            AssertEquals(docs[id], termVectors[docID]);
                        }
                    }
                }
                catch (System.IO.IOException e)
                {
                    throw new System.IO.IOException(e);
                }
            });
            foreach (string id in ids)
            {
                Org.Apache.Lucene.Document.Document doc = AddId(docs[id].ToDocument(), id);
                if (indexSort != null)
                {
                    foreach (SortField sortField in indexSort.GetSort())
                    {
                        doc.Add(new NumericDocValuesField(sortField.GetField(), TestUtil.NextInt(Random(), 0, 1024)));
                    }
                }

                if (Random().NextInt(100) < 5)
                {
                    // add via foreign writer
                    Org.Apache.Lucene.Index.IndexWriterConfig otherIwc = NewIndexWriterConfig();
                    if (indexSort != null)
                    {
                        otherIwc.SetIndexSort(indexSort);
                    }

                    using (Org.Apache.Lucene.Store.Directory otherDir = NewDirectory())
                    using (RandomIndexWriter otherIw = new RandomIndexWriter(Random(), otherDir, otherIwc))
                    {
                        otherIw.AddDocument(doc);
                        using (Org.Apache.Lucene.Index.DirectoryReader otherReader = otherIw.GetReader())
                        {
                            TestUtil.AddIndexesSlowly(writer.w, otherReader);
                        }
                    }
                }
                else
                {
                    writer.AddDocument(doc);
                }

                liveDocIDs.Add(id);
                if (allowDeletes && Random().NextInt(100) < 20)
                {
                    string deleteId = liveDocIDs.Remove(Random().NextInt(liveDocIDs.Count));
                    writer.DeleteDocuments(new Term("id", deleteId));
                }

                if (Rarely())
                {
                    writer.Commit();
                    verifyTermVectors.Run();
                }

                if (Rarely())
                {
                    writer.ForceMerge(1);
                    verifyTermVectors.Run();
                }
            }

            verifyTermVectors.Run();
            writer.ForceMerge(1);
            verifyTermVectors.Run();
            IOUtils.Dispose(writer, dir);
        }
    }

    public virtual void TestMerge()
    {
        DoTestMerge(null, false);
    }

    public virtual void TestMergeWithDeletes()
    {
        DoTestMerge(null, true);
    }

    public virtual void TestMergeWithIndexSort()
    {
        SortField[] sortFields = new SortField[TestUtil.NextInt(Random(), 1, 2)];
        for (int i = 0; i < sortFields.Length; i++)
        {
            sortFields[i] = new SortField("sort_field_" + i, SortField.Type.LONG);
        }

        DoTestMerge(new Sort(sortFields), false);
    }

    public virtual void TestMergeWithIndexSortAndDeletes()
    {
        SortField[] sortFields = new SortField[TestUtil.NextInt(Random(), 1, 2)];
        for (int i = 0; i < sortFields.Length; i++)
        {
            sortFields[i] = new SortField("sort_field_" + i, SortField.Type.LONG);
        }

        DoTestMerge(new Sort(sortFields), true);
    }

    // run random tests from different threads to make sure the per-thread clones
    // don't share mutable data
    public virtual void TestClone()
    {
        RandomDocumentFactory docFactory = new RandomDocumentFactory(5, 20);
        int numDocs = AtLeast(50);
        foreach (Options options in ValidOptions())
        {
            RandomDocument[] docs = new RandomDocument[numDocs];
            for (int i = 0; i < numDocs; ++i)
            {
                docs[i] = docFactory.NewDocument(TestUtil.NextInt(Random(), 1, 3), AtLeast(10), options);
            }

            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
            for (int i = 0; i < numDocs; ++i)
            {
                writer.AddDocument(AddId(docs[i].ToDocument(), "" + i));
            }

            IndexReader reader = writer.GetReader();
            TermVectors termVectors = reader.TermVectors();
            for (int i = 0; i < numDocs; ++i)
            {
                int docID = DocID(reader, "" + i);
                AssertEquals(docs[i], termVectors[docID]);
            }

            AtomicReference<Exception> exception = new AtomicReference();
            ThreadWrapper[] threads = new ThreadWrapper[2];
            for (int i = 0; i < threads.Length; ++i)
            {
                threads[i] = new AnonymousThreadWrapper(reader, numDocs, docs, exception);
            }

            foreach (ThreadWrapper thread in threads)
            {
                thread.Start();
            }

            foreach (ThreadWrapper thread in threads)
            {
                thread.Join();
            }

            reader.Dispose();
            writer.Dispose();
            dir.Dispose();
            AssertNull("One thread threw an exception", exception.Get());
        }
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                TermVectors termVectors = reader.TermVectors();
                for (int i = 0; i < AtLeast(100); ++i)
                {
                    int idx = Random().NextInt(numDocs);
                    int docID = DocID(reader, "" + idx);
                    AssertEquals(docs[idx], termVectors[docID]);
                }
            }
            catch (Exception t)
            {
                exception.Set(t);
            }
        }

        private readonly IndexReader reader;
        private readonly int numDocs;
        private readonly RandomDocument[] docs;
        private readonly AtomicReference<Exception> exception;
        public AnonymousThreadWrapper(IndexReader reader, int numDocs, RandomDocument[] docs, AtomicReference<Exception> exception)
        {
            this.reader = reader;
            this.numDocs = numDocs;
            this.docs = docs;
            this.exception = exception;
        }
    }

    public virtual void TestPostingsEnumFreqs()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new AnonymousAnalyzer());
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetStoreTermVectors(true);
        doc.Add(new Org.Apache.Lucene.Document.Field("foo", "bar bar", ft));
        iw.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(iw);
        Terms terms = GetOnlyLeafReader(reader).TermVectors().Get(0, "foo");
        Org.Apache.Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
        AssertNotNull(termsEnum);
        AssertEquals(NewBytesRef("bar"), termsEnum.Next());
        // simple use (FREQS)
        PostingsEnum postings = termsEnum.Postings(null);
        AssertEquals(-1, postings.DocID());
        AssertEquals(0, postings.NextDoc());
        AssertEquals(2, postings.Freq());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings.NextDoc());
        // termsenum reuse (FREQS)
        PostingsEnum postings2 = termsEnum.Postings(postings);
        AssertNotNull(postings2);
        // and it had better work
        AssertEquals(-1, postings2.DocID());
        AssertEquals(0, postings2.NextDoc());
        AssertEquals(2, postings2.Freq());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings2.NextDoc());
        // asking for docs only: ok
        PostingsEnum docsOnly = termsEnum.Postings(null, PostingsEnum.NONE);
        AssertEquals(-1, docsOnly.DocID());
        AssertEquals(0, docsOnly.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly.Freq() == 1 || docsOnly.Freq() == 2);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsOnly.NextDoc());
        // reuse that too
        PostingsEnum docsOnly2 = termsEnum.Postings(docsOnly, PostingsEnum.NONE);
        AssertNotNull(docsOnly2);
        // and it had better work
        AssertEquals(-1, docsOnly2.DocID());
        AssertEquals(0, docsOnly2.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly.Freq() == 1 || docsOnly.Freq() == 2);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsOnly2.NextDoc());
        // asking for any flags: ok
        foreach (int flag in new int[]
        {
            NONE,
            FREQS,
            POSITIONS,
            PAYLOADS,
            OFFSETS,
            ALL
        }

        )
        {
            postings = termsEnum.Postings(null, flag);
            AssertEquals(-1, postings.DocID());
            AssertEquals(0, postings.NextDoc());
            if (flag != NONE)
            {
                AssertEquals(2, postings.Freq());
            }

            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings.NextDoc());
            // reuse that too
            postings2 = termsEnum.Postings(postings, flag);
            AssertNotNull(postings2);
            // and it had better work
            AssertEquals(-1, postings2.DocID());
            AssertEquals(0, postings2.NextDoc());
            if (flag != NONE)
            {
                AssertEquals(2, postings2.Freq());
            }

            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings2.NextDoc());
        }

        iw.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MockTokenizer());
        }
    }

    public virtual void TestPostingsEnumPositions()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new AnonymousAnalyzer1());
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetStoreTermVectors(true);
        ft.SetStoreTermVectorPositions(true);
        doc.Add(new Org.Apache.Lucene.Document.Field("foo", "bar bar", ft));
        iw.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(iw);
        Terms terms = GetOnlyLeafReader(reader).TermVectors().Get(0, "foo");
        Org.Apache.Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
        AssertNotNull(termsEnum);
        AssertEquals(NewBytesRef("bar"), termsEnum.Next());
        // simple use (FREQS)
        PostingsEnum postings = termsEnum.Postings(null);
        AssertEquals(-1, postings.DocID());
        AssertEquals(0, postings.NextDoc());
        AssertEquals(2, postings.Freq());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings.NextDoc());
        // termsenum reuse (FREQS)
        PostingsEnum postings2 = termsEnum.Postings(postings);
        AssertNotNull(postings2);
        // and it had better work
        AssertEquals(-1, postings2.DocID());
        AssertEquals(0, postings2.NextDoc());
        AssertEquals(2, postings2.Freq());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings2.NextDoc());
        // asking for docs only: ok
        PostingsEnum docsOnly = termsEnum.Postings(null, PostingsEnum.NONE);
        AssertEquals(-1, docsOnly.DocID());
        AssertEquals(0, docsOnly.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly.Freq() == 1 || docsOnly.Freq() == 2);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsOnly.NextDoc());
        // reuse that too
        PostingsEnum docsOnly2 = termsEnum.Postings(docsOnly, PostingsEnum.NONE);
        AssertNotNull(docsOnly2);
        // and it had better work
        AssertEquals(-1, docsOnly2.DocID());
        AssertEquals(0, docsOnly2.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly2.Freq() == 1 || docsOnly2.Freq() == 2);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsOnly2.NextDoc());
        // asking for positions, ok
        PostingsEnum docsAndPositionsEnum = termsEnum.Postings(null, PostingsEnum.POSITIONS);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        // now reuse the positions
        PostingsEnum docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.POSITIONS);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        // payloads, offsets, etc don't cause an error if they aren't there
        docsAndPositionsEnum = termsEnum.Postings(null, PostingsEnum.PAYLOADS);
        AssertNotNull(docsAndPositionsEnum);
        // but make sure they work
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        // reuse
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.PAYLOADS);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        docsAndPositionsEnum = termsEnum.Postings(null, PostingsEnum.OFFSETS);
        AssertNotNull(docsAndPositionsEnum);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        // reuse
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.OFFSETS);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        docsAndPositionsEnum = termsEnum.Postings(null, PostingsEnum.ALL);
        AssertNotNull(docsAndPositionsEnum);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.ALL);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        iw.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MockTokenizer());
        }
    }

    public virtual void TestPostingsEnumOffsets()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new AnonymousAnalyzer2());
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetStoreTermVectors(true);
        ft.SetStoreTermVectorPositions(true);
        ft.SetStoreTermVectorOffsets(true);
        doc.Add(new Org.Apache.Lucene.Document.Field("foo", "bar bar", ft));
        iw.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(iw);
        Terms terms = GetOnlyLeafReader(reader).TermVectors().Get(0, "foo");
        Org.Apache.Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
        AssertNotNull(termsEnum);
        AssertEquals(NewBytesRef("bar"), termsEnum.Next());
        // simple usage (FREQS)
        PostingsEnum postings = termsEnum.Postings(null);
        AssertEquals(-1, postings.DocID());
        AssertEquals(0, postings.NextDoc());
        AssertEquals(2, postings.Freq());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings.NextDoc());
        // termsenum reuse (FREQS)
        PostingsEnum postings2 = termsEnum.Postings(postings);
        AssertNotNull(postings2);
        // and it had better work
        AssertEquals(-1, postings2.DocID());
        AssertEquals(0, postings2.NextDoc());
        AssertEquals(2, postings2.Freq());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings2.NextDoc());
        // asking for docs only: ok
        PostingsEnum docsOnly = termsEnum.Postings(null, PostingsEnum.NONE);
        AssertEquals(-1, docsOnly.DocID());
        AssertEquals(0, docsOnly.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly.Freq() == 1 || docsOnly.Freq() == 2);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsOnly.NextDoc());
        // reuse that too
        PostingsEnum docsOnly2 = termsEnum.Postings(docsOnly, PostingsEnum.NONE);
        AssertNotNull(docsOnly2);
        // and it had better work
        AssertEquals(-1, docsOnly2.DocID());
        AssertEquals(0, docsOnly2.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly2.Freq() == 1 || docsOnly2.Freq() == 2);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsOnly2.NextDoc());
        // asking for positions, ok
        PostingsEnum docsAndPositionsEnum = termsEnum.Postings(null, PostingsEnum.POSITIONS);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.StartOffset() == -1 || docsAndPositionsEnum.StartOffset() == 0);
        AssertTrue(docsAndPositionsEnum.EndOffset() == -1 || docsAndPositionsEnum.EndOffset() == 3);
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.StartOffset() == -1 || docsAndPositionsEnum.StartOffset() == 4);
        AssertTrue(docsAndPositionsEnum.EndOffset() == -1 || docsAndPositionsEnum.EndOffset() == 7);
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        // now reuse the positions
        PostingsEnum docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.POSITIONS);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.StartOffset() == -1 || docsAndPositionsEnum2.StartOffset() == 0);
        AssertTrue(docsAndPositionsEnum2.EndOffset() == -1 || docsAndPositionsEnum2.EndOffset() == 3);
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.StartOffset() == -1 || docsAndPositionsEnum2.StartOffset() == 4);
        AssertTrue(docsAndPositionsEnum2.EndOffset() == -1 || docsAndPositionsEnum2.EndOffset() == 7);
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        // payloads don't cause an error if they aren't there
        docsAndPositionsEnum = termsEnum.Postings(null, PostingsEnum.PAYLOADS);
        AssertNotNull(docsAndPositionsEnum);
        // but make sure they work
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.StartOffset() == -1 || docsAndPositionsEnum.StartOffset() == 0);
        AssertTrue(docsAndPositionsEnum.EndOffset() == -1 || docsAndPositionsEnum.EndOffset() == 3);
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.StartOffset() == -1 || docsAndPositionsEnum.StartOffset() == 4);
        AssertTrue(docsAndPositionsEnum.EndOffset() == -1 || docsAndPositionsEnum.EndOffset() == 7);
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        // reuse
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.PAYLOADS);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.StartOffset() == -1 || docsAndPositionsEnum2.StartOffset() == 0);
        AssertTrue(docsAndPositionsEnum2.EndOffset() == -1 || docsAndPositionsEnum2.EndOffset() == 3);
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.StartOffset() == -1 || docsAndPositionsEnum2.StartOffset() == 4);
        AssertTrue(docsAndPositionsEnum2.EndOffset() == -1 || docsAndPositionsEnum2.EndOffset() == 7);
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        docsAndPositionsEnum = termsEnum.Postings(null, PostingsEnum.OFFSETS);
        AssertNotNull(docsAndPositionsEnum);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        AssertEquals(0, docsAndPositionsEnum.StartOffset());
        AssertEquals(3, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        AssertEquals(4, docsAndPositionsEnum.StartOffset());
        AssertEquals(7, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        // reuse
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.OFFSETS);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        AssertEquals(0, docsAndPositionsEnum2.StartOffset());
        AssertEquals(3, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(4, docsAndPositionsEnum2.StartOffset());
        AssertEquals(7, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        docsAndPositionsEnum = termsEnum.Postings(null, PostingsEnum.ALL);
        AssertNotNull(docsAndPositionsEnum);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        AssertEquals(0, docsAndPositionsEnum.StartOffset());
        AssertEquals(3, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        AssertEquals(4, docsAndPositionsEnum.StartOffset());
        AssertEquals(7, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.ALL);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        AssertEquals(0, docsAndPositionsEnum2.StartOffset());
        AssertEquals(3, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(4, docsAndPositionsEnum2.StartOffset());
        AssertEquals(7, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        iw.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MockTokenizer());
        }
    }

    public virtual void TestPostingsEnumOffsetsWithoutPositions()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new AnonymousAnalyzer3());
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetStoreTermVectors(true);
        ft.SetStoreTermVectorOffsets(true);
        doc.Add(new Org.Apache.Lucene.Document.Field("foo", "bar bar", ft));
        iw.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(iw);
        Terms terms = GetOnlyLeafReader(reader).TermVectors().Get(0, "foo");
        Org.Apache.Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
        AssertNotNull(termsEnum);
        AssertEquals(NewBytesRef("bar"), termsEnum.Next());
        // simple usage (FREQS)
        PostingsEnum postings = termsEnum.Postings(null);
        AssertEquals(-1, postings.DocID());
        AssertEquals(0, postings.NextDoc());
        AssertEquals(2, postings.Freq());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings.NextDoc());
        // termsenum reuse (FREQS)
        PostingsEnum postings2 = termsEnum.Postings(postings);
        AssertNotNull(postings2);
        // and it had better work
        AssertEquals(-1, postings2.DocID());
        AssertEquals(0, postings2.NextDoc());
        AssertEquals(2, postings2.Freq());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings2.NextDoc());
        // asking for docs only: ok
        PostingsEnum docsOnly = termsEnum.Postings(null, PostingsEnum.NONE);
        AssertEquals(-1, docsOnly.DocID());
        AssertEquals(0, docsOnly.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly.Freq() == 1 || docsOnly.Freq() == 2);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsOnly.NextDoc());
        // reuse that too
        PostingsEnum docsOnly2 = termsEnum.Postings(docsOnly, PostingsEnum.NONE);
        AssertNotNull(docsOnly2);
        // and it had better work
        AssertEquals(-1, docsOnly2.DocID());
        AssertEquals(0, docsOnly2.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly2.Freq() == 1 || docsOnly2.Freq() == 2);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsOnly2.NextDoc());
        // asking for positions, ok
        PostingsEnum docsAndPositionsEnum = termsEnum.Postings(null, PostingsEnum.POSITIONS);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(-1, docsAndPositionsEnum.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.StartOffset() == -1 || docsAndPositionsEnum.StartOffset() == 0);
        AssertTrue(docsAndPositionsEnum.EndOffset() == -1 || docsAndPositionsEnum.EndOffset() == 3);
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(-1, docsAndPositionsEnum.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.StartOffset() == -1 || docsAndPositionsEnum.StartOffset() == 4);
        AssertTrue(docsAndPositionsEnum.EndOffset() == -1 || docsAndPositionsEnum.EndOffset() == 7);
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        // now reuse the positions
        PostingsEnum docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.POSITIONS);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(-1, docsAndPositionsEnum2.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.StartOffset() == -1 || docsAndPositionsEnum2.StartOffset() == 0);
        AssertTrue(docsAndPositionsEnum2.EndOffset() == -1 || docsAndPositionsEnum2.EndOffset() == 3);
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(-1, docsAndPositionsEnum2.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.StartOffset() == -1 || docsAndPositionsEnum2.StartOffset() == 4);
        AssertTrue(docsAndPositionsEnum2.EndOffset() == -1 || docsAndPositionsEnum2.EndOffset() == 7);
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        // payloads don't cause an error if they aren't there
        docsAndPositionsEnum = termsEnum.Postings(null, PostingsEnum.PAYLOADS);
        AssertNotNull(docsAndPositionsEnum);
        // but make sure they work
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(-1, docsAndPositionsEnum.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.StartOffset() == -1 || docsAndPositionsEnum.StartOffset() == 0);
        AssertTrue(docsAndPositionsEnum.EndOffset() == -1 || docsAndPositionsEnum.EndOffset() == 3);
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(-1, docsAndPositionsEnum.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.StartOffset() == -1 || docsAndPositionsEnum.StartOffset() == 4);
        AssertTrue(docsAndPositionsEnum.EndOffset() == -1 || docsAndPositionsEnum.EndOffset() == 7);
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        // reuse
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.PAYLOADS);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(-1, docsAndPositionsEnum2.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.StartOffset() == -1 || docsAndPositionsEnum2.StartOffset() == 0);
        AssertTrue(docsAndPositionsEnum2.EndOffset() == -1 || docsAndPositionsEnum2.EndOffset() == 3);
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(-1, docsAndPositionsEnum2.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.StartOffset() == -1 || docsAndPositionsEnum2.StartOffset() == 4);
        AssertTrue(docsAndPositionsEnum2.EndOffset() == -1 || docsAndPositionsEnum2.EndOffset() == 7);
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        docsAndPositionsEnum = termsEnum.Postings(null, PostingsEnum.OFFSETS);
        AssertNotNull(docsAndPositionsEnum);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(-1, docsAndPositionsEnum.NextPosition());
        AssertEquals(0, docsAndPositionsEnum.StartOffset());
        AssertEquals(3, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(-1, docsAndPositionsEnum.NextPosition());
        AssertEquals(4, docsAndPositionsEnum.StartOffset());
        AssertEquals(7, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        // reuse
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.OFFSETS);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(-1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(0, docsAndPositionsEnum2.StartOffset());
        AssertEquals(3, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(-1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(4, docsAndPositionsEnum2.StartOffset());
        AssertEquals(7, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        docsAndPositionsEnum = termsEnum.Postings(null, PostingsEnum.ALL);
        AssertNotNull(docsAndPositionsEnum);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(-1, docsAndPositionsEnum.NextPosition());
        AssertEquals(0, docsAndPositionsEnum.StartOffset());
        AssertEquals(3, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(-1, docsAndPositionsEnum.NextPosition());
        AssertEquals(4, docsAndPositionsEnum.StartOffset());
        AssertEquals(7, docsAndPositionsEnum.EndOffset());
        AssertNull(docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.ALL);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(-1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(0, docsAndPositionsEnum2.StartOffset());
        AssertEquals(3, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(-1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(4, docsAndPositionsEnum2.StartOffset());
        AssertEquals(7, docsAndPositionsEnum2.EndOffset());
        AssertNull(docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        iw.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousAnalyzer3 : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MockTokenizer());
        }
    }

    public virtual void TestPostingsEnumPayloads()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(null);
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Token token1 = new Token("bar", 0, 3);
        token1.SetPayload(NewBytesRef("pay1"));
        Token token2 = new Token("bar", 4, 7);
        token2.SetPayload(NewBytesRef("pay2"));
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetStoreTermVectors(true);
        ft.SetStoreTermVectorPositions(true);
        ft.SetStoreTermVectorPayloads(true);
        doc.Add(new Org.Apache.Lucene.Document.Field("foo", new CannedTokenStream(token1, token2), ft));
        iw.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(iw);
        Terms terms = GetOnlyLeafReader(reader).TermVectors().Get(0, "foo");
        Org.Apache.Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
        AssertNotNull(termsEnum);
        AssertEquals(NewBytesRef("bar"), termsEnum.Next());
        // sugar method (FREQS)
        PostingsEnum postings = termsEnum.Postings(null);
        AssertEquals(-1, postings.DocID());
        AssertEquals(0, postings.NextDoc());
        AssertEquals(2, postings.Freq());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings.NextDoc());
        // termsenum reuse (FREQS)
        PostingsEnum postings2 = termsEnum.Postings(postings);
        AssertNotNull(postings2);
        // and it had better work
        AssertEquals(-1, postings2.DocID());
        AssertEquals(0, postings2.NextDoc());
        AssertEquals(2, postings2.Freq());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings2.NextDoc());
        // asking for docs only: ok
        PostingsEnum docsOnly = termsEnum.Postings(null, PostingsEnum.NONE);
        AssertEquals(-1, docsOnly.DocID());
        AssertEquals(0, docsOnly.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly.Freq() == 1 || docsOnly.Freq() == 2);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsOnly.NextDoc());
        // reuse that too
        PostingsEnum docsOnly2 = termsEnum.Postings(docsOnly, PostingsEnum.NONE);
        AssertNotNull(docsOnly2);
        // and it had better work
        AssertEquals(-1, docsOnly2.DocID());
        AssertEquals(0, docsOnly2.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly2.Freq() == 1 || docsOnly2.Freq() == 2);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsOnly2.NextDoc());
        // asking for positions, ok
        PostingsEnum docsAndPositionsEnum = termsEnum.Postings(null, PostingsEnum.POSITIONS);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.GetPayload() == null || NewBytesRef("pay1").Equals(docsAndPositionsEnum.GetPayload()));
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.GetPayload() == null || NewBytesRef("pay2").Equals(docsAndPositionsEnum.GetPayload()));
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        // now reuse the positions
        PostingsEnum docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.POSITIONS);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.GetPayload() == null || NewBytesRef("pay1").Equals(docsAndPositionsEnum2.GetPayload()));
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.GetPayload() == null || NewBytesRef("pay2").Equals(docsAndPositionsEnum2.GetPayload()));
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        // payloads
        docsAndPositionsEnum = termsEnum.Postings(null, PostingsEnum.PAYLOADS);
        AssertNotNull(docsAndPositionsEnum);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        AssertEquals(NewBytesRef("pay1"), docsAndPositionsEnum.GetPayload());
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        AssertEquals(NewBytesRef("pay2"), docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        // reuse
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.PAYLOADS);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        AssertEquals(NewBytesRef("pay1"), docsAndPositionsEnum2.GetPayload());
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        AssertEquals(NewBytesRef("pay2"), docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        docsAndPositionsEnum = termsEnum.Postings(null, PostingsEnum.OFFSETS);
        AssertNotNull(docsAndPositionsEnum);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.GetPayload() == null || NewBytesRef("pay1").Equals(docsAndPositionsEnum.GetPayload()));
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.GetPayload() == null || NewBytesRef("pay2").Equals(docsAndPositionsEnum.GetPayload()));
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        // reuse
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.OFFSETS);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.GetPayload() == null || NewBytesRef("pay1").Equals(docsAndPositionsEnum2.GetPayload()));
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.GetPayload() == null || NewBytesRef("pay2").Equals(docsAndPositionsEnum2.GetPayload()));
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        docsAndPositionsEnum = termsEnum.Postings(null, PostingsEnum.ALL);
        AssertNotNull(docsAndPositionsEnum);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        AssertEquals(NewBytesRef("pay1"), docsAndPositionsEnum.GetPayload());
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum.EndOffset());
        AssertEquals(NewBytesRef("pay2"), docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.ALL);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        AssertEquals(NewBytesRef("pay1"), docsAndPositionsEnum2.GetPayload());
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(-1, docsAndPositionsEnum2.StartOffset());
        AssertEquals(-1, docsAndPositionsEnum2.EndOffset());
        AssertEquals(NewBytesRef("pay2"), docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        iw.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestPostingsEnumAll()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(null);
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Token token1 = new Token("bar", 0, 3);
        token1.SetPayload(NewBytesRef("pay1"));
        Token token2 = new Token("bar", 4, 7);
        token2.SetPayload(NewBytesRef("pay2"));
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetStoreTermVectors(true);
        ft.SetStoreTermVectorPositions(true);
        ft.SetStoreTermVectorPayloads(true);
        ft.SetStoreTermVectorOffsets(true);
        doc.Add(new Org.Apache.Lucene.Document.Field("foo", new CannedTokenStream(token1, token2), ft));
        iw.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(iw);
        Terms terms = GetOnlyLeafReader(reader).TermVectors().Get(0, "foo");
        Org.Apache.Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
        AssertNotNull(termsEnum);
        AssertEquals(NewBytesRef("bar"), termsEnum.Next());
        // sugar method (FREQS)
        PostingsEnum postings = termsEnum.Postings(null);
        AssertEquals(-1, postings.DocID());
        AssertEquals(0, postings.NextDoc());
        AssertEquals(2, postings.Freq());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings.NextDoc());
        // termsenum reuse (FREQS)
        PostingsEnum postings2 = termsEnum.Postings(postings);
        AssertNotNull(postings2);
        // and it had better work
        AssertEquals(-1, postings2.DocID());
        AssertEquals(0, postings2.NextDoc());
        AssertEquals(2, postings2.Freq());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings2.NextDoc());
        // asking for docs only: ok
        PostingsEnum docsOnly = termsEnum.Postings(null, PostingsEnum.NONE);
        AssertEquals(-1, docsOnly.DocID());
        AssertEquals(0, docsOnly.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly.Freq() == 1 || docsOnly.Freq() == 2);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsOnly.NextDoc());
        // reuse that too
        PostingsEnum docsOnly2 = termsEnum.Postings(docsOnly, PostingsEnum.NONE);
        AssertNotNull(docsOnly2);
        // and it had better work
        AssertEquals(-1, docsOnly2.DocID());
        AssertEquals(0, docsOnly2.NextDoc());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsOnly2.Freq() == 1 || docsOnly2.Freq() == 2);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsOnly2.NextDoc());
        // asking for positions, ok
        PostingsEnum docsAndPositionsEnum = termsEnum.Postings(null, PostingsEnum.POSITIONS);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.StartOffset() == -1 || docsAndPositionsEnum.StartOffset() == 0);
        AssertTrue(docsAndPositionsEnum.EndOffset() == -1 || docsAndPositionsEnum.EndOffset() == 3);
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.GetPayload() == null || NewBytesRef("pay1").Equals(docsAndPositionsEnum.GetPayload()));
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.StartOffset() == -1 || docsAndPositionsEnum.StartOffset() == 4);
        AssertTrue(docsAndPositionsEnum.EndOffset() == -1 || docsAndPositionsEnum.EndOffset() == 7);
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.GetPayload() == null || NewBytesRef("pay2").Equals(docsAndPositionsEnum.GetPayload()));
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        // now reuse the positions
        PostingsEnum docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.POSITIONS);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.StartOffset() == -1 || docsAndPositionsEnum2.StartOffset() == 0);
        AssertTrue(docsAndPositionsEnum2.EndOffset() == -1 || docsAndPositionsEnum2.EndOffset() == 3);
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.GetPayload() == null || NewBytesRef("pay1").Equals(docsAndPositionsEnum2.GetPayload()));
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.StartOffset() == -1 || docsAndPositionsEnum2.StartOffset() == 4);
        AssertTrue(docsAndPositionsEnum2.EndOffset() == -1 || docsAndPositionsEnum2.EndOffset() == 7);
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.GetPayload() == null || NewBytesRef("pay2").Equals(docsAndPositionsEnum2.GetPayload()));
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        // payloads
        docsAndPositionsEnum = termsEnum.Postings(null, PostingsEnum.PAYLOADS);
        AssertNotNull(docsAndPositionsEnum);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.StartOffset() == -1 || docsAndPositionsEnum.StartOffset() == 0);
        AssertTrue(docsAndPositionsEnum.EndOffset() == -1 || docsAndPositionsEnum.EndOffset() == 3);
        AssertEquals(NewBytesRef("pay1"), docsAndPositionsEnum.GetPayload());
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.StartOffset() == -1 || docsAndPositionsEnum.StartOffset() == 4);
        AssertTrue(docsAndPositionsEnum.EndOffset() == -1 || docsAndPositionsEnum.EndOffset() == 7);
        AssertEquals(NewBytesRef("pay2"), docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        // reuse
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.PAYLOADS);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.StartOffset() == -1 || docsAndPositionsEnum2.StartOffset() == 0);
        AssertTrue(docsAndPositionsEnum2.EndOffset() == -1 || docsAndPositionsEnum2.EndOffset() == 3);
        AssertEquals(NewBytesRef("pay1"), docsAndPositionsEnum2.GetPayload());
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.StartOffset() == -1 || docsAndPositionsEnum2.StartOffset() == 4);
        AssertTrue(docsAndPositionsEnum2.EndOffset() == -1 || docsAndPositionsEnum2.EndOffset() == 7);
        AssertEquals(NewBytesRef("pay2"), docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        docsAndPositionsEnum = termsEnum.Postings(null, PostingsEnum.OFFSETS);
        AssertNotNull(docsAndPositionsEnum);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        AssertEquals(0, docsAndPositionsEnum.StartOffset());
        AssertEquals(3, docsAndPositionsEnum.EndOffset());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.GetPayload() == null || NewBytesRef("pay1").Equals(docsAndPositionsEnum.GetPayload()));
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        AssertEquals(4, docsAndPositionsEnum.StartOffset());
        AssertEquals(7, docsAndPositionsEnum.EndOffset());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum.GetPayload() == null || NewBytesRef("pay2").Equals(docsAndPositionsEnum.GetPayload()));
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        // reuse
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.OFFSETS);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        AssertEquals(0, docsAndPositionsEnum2.StartOffset());
        AssertEquals(3, docsAndPositionsEnum2.EndOffset());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.GetPayload() == null || NewBytesRef("pay1").Equals(docsAndPositionsEnum2.GetPayload()));
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(4, docsAndPositionsEnum2.StartOffset());
        AssertEquals(7, docsAndPositionsEnum2.EndOffset());
        // we don't define what it is, but if its something else, we should look into it?
        AssertTrue(docsAndPositionsEnum2.GetPayload() == null || NewBytesRef("pay2").Equals(docsAndPositionsEnum2.GetPayload()));
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        docsAndPositionsEnum = termsEnum.Postings(null, PostingsEnum.ALL);
        AssertNotNull(docsAndPositionsEnum);
        AssertEquals(-1, docsAndPositionsEnum.DocID());
        AssertEquals(0, docsAndPositionsEnum.NextDoc());
        AssertEquals(2, docsAndPositionsEnum.Freq());
        AssertEquals(0, docsAndPositionsEnum.NextPosition());
        AssertEquals(0, docsAndPositionsEnum.StartOffset());
        AssertEquals(3, docsAndPositionsEnum.EndOffset());
        AssertEquals(NewBytesRef("pay1"), docsAndPositionsEnum.GetPayload());
        AssertEquals(1, docsAndPositionsEnum.NextPosition());
        AssertEquals(4, docsAndPositionsEnum.StartOffset());
        AssertEquals(7, docsAndPositionsEnum.EndOffset());
        AssertEquals(NewBytesRef("pay2"), docsAndPositionsEnum.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum.NextDoc());
        docsAndPositionsEnum2 = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.ALL);
        AssertEquals(-1, docsAndPositionsEnum2.DocID());
        AssertEquals(0, docsAndPositionsEnum2.NextDoc());
        AssertEquals(2, docsAndPositionsEnum2.Freq());
        AssertEquals(0, docsAndPositionsEnum2.NextPosition());
        AssertEquals(0, docsAndPositionsEnum2.StartOffset());
        AssertEquals(3, docsAndPositionsEnum2.EndOffset());
        AssertEquals(NewBytesRef("pay1"), docsAndPositionsEnum2.GetPayload());
        AssertEquals(1, docsAndPositionsEnum2.NextPosition());
        AssertEquals(4, docsAndPositionsEnum2.StartOffset());
        AssertEquals(7, docsAndPositionsEnum2.EndOffset());
        AssertEquals(NewBytesRef("pay2"), docsAndPositionsEnum2.GetPayload());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docsAndPositionsEnum2.NextDoc());
        iw.Dispose();
        reader.Dispose();
        dir.Dispose();
    }
}