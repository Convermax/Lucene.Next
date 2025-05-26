using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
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

namespace Org.Apache.Lucene.Index;
public class TestCodecs : LuceneTestCase
{
    private static string[] fieldNames = new string[]
    {
        "one",
        "two",
        "three",
        "four"
    };
    private static int NUM_TEST_ITER;
    private static readonly int NUM_TEST_THREADS = 3;
    private static readonly int NUM_FIELDS = 4;
    // must be > 16 to test skipping
    private static readonly int NUM_TERMS_RAND = 50;
    // must be > 16 to test skipping
    private static readonly int DOC_FREQ_RAND = 500;
    private static readonly int TERM_DOC_FREQ_RAND = 20;
    public static void BeforeClass()
    {
        NUM_TEST_ITER = AtLeast(20);
    }

    internal class FieldData : IComparable<FieldData>
    {
        internal readonly FieldInfo fieldInfo;
        internal readonly TermData[] terms;
        internal readonly bool omitTF;
        internal readonly bool storePayloads;
        public FieldData(string name, FieldInfos.Builder fieldInfos, TermData[] terms, bool omitTF, bool storePayloads)
        {
            this.omitTF = omitTF;
            this.storePayloads = storePayloads;
            // TODO: change this test to use all three
            FieldInfo fieldInfo0 = fieldInfos.FieldInfo(name);
            if (fieldInfo0 != null)
            {
                fieldInfo = fieldInfo0;
            }
            else
            {
                IndexOptions indexOptions = omitTF ? IndexOptions.DOCS : IndexOptions.DOCS_AND_FREQS_AND_POSITIONS;
                fieldInfo = fieldInfos.Add(new FieldInfo(name, -1, false, false, storePayloads, indexOptions, DocValuesType.NONE, DocValuesSkipIndexType.NONE, -1, new Dictionary(), 0, 0, 0, 0, VectorEncoding.FLOAT32, VectorSimilarityFunction.EUCLIDEAN, false, false));
            }

            this.terms = terms;
            for (int i = 0; i < terms.Length; i++)
                terms[i].field = this;
            DummyArrays.Sort(terms);
        }

        public virtual int CompareTo(FieldData other)
        {
            return fieldInfo.name.CompareTo(other.fieldInfo.name);
        }
    }

    internal class PositionData
    {
        internal int pos;
        internal BytesRef payload;
        internal PositionData(int pos, BytesRef payload)
        {
            this.pos = pos;
            this.payload = payload;
        }
    }

    internal class TermData : IComparable<TermData>
    {
        internal string text2;
        internal readonly BytesRef text;
        internal int[] docs;
        internal PositionData[][] positions;
        internal FieldData field;
        public TermData(string text, int[] docs, PositionData[][] positions)
        {
            this.text = new BytesRef(text);
            this.text2 = text;
            this.docs = docs;
            this.positions = positions;
        }

        public virtual int CompareTo(TermData o)
        {
            return text.CompareTo(o.text);
        }
    }

    private static readonly string SEGMENT = "0";
    internal virtual TermData[] MakeRandomTerms(bool omitTF, bool storePayloads)
    {
        int numTerms = 1 + Random().NextInt(NUM_TERMS_RAND);
        // final int numTerms = 2;
        TermData[] terms = new TermData[numTerms];
        HashSet<string> termsSeen = new HashSet();
        for (int i = 0; i < numTerms; i++)
        {
            // Make term text
            string text2;
            while (true)
            {
                text2 = TestUtil.RandomUnicodeString(Random());
                if (!termsSeen.Contains(text2) && !text2.EndsWith("."))
                {
                    termsSeen.Add(text2);
                    break;
                }
            }

            int docFreq = 1 + Random().NextInt(DOC_FREQ_RAND);
            int[] docs = new int[docFreq];
            PositionData[][] positions;
            if (!omitTF)
                positions = new PositionData[docFreq][];
            else
                positions = null;
            int docID = 0;
            for (int j = 0; j < docFreq; j++)
            {
                docID += TestUtil.NextInt(Random(), 1, 10);
                docs[j] = docID;
                if (!omitTF)
                {
                    int termFreq = 1 + Random().NextInt(TERM_DOC_FREQ_RAND);
                    positions[j] = new PositionData[termFreq];
                    int position = 0;
                    for (int k = 0; k < termFreq; k++)
                    {
                        position += TestUtil.NextInt(Random(), 1, 10);
                        BytesRef payload;
                        if (storePayloads && Random().NextInt(4) == 0)
                        {
                            byte[] bytes = new byte[1 + Random().NextInt(5)];
                            for (int l = 0; l < bytes.Length; l++)
                            {
                                bytes[l] = (byte)(Random().NextInt(255));
                            }

                            payload = new BytesRef(bytes);
                        }
                        else
                        {
                            payload = null;
                        }

                        positions[j][k] = new PositionData(position, payload);
                    }
                }
            }

            terms[i] = new TermData(text2, docs, positions);
        }

        return terms;
    }

    public virtual void TestFixedPostings()
    {
        int NUM_TERMS = 100;
        TermData[] terms = new TermData[NUM_TERMS];
        for (int i = 0; i < NUM_TERMS; i++)
        {
            int[] docs = new int[]
            {
                i
            };
            string text = Convert.ToString(i, Character.MAX_RADIX);
            terms[i] = new TermData(text, docs, null);
        }

        FieldInfos.Builder builder = new FieldInfos.Builder(new FieldInfos.FieldNumbers(null, null));
        FieldData field = new FieldData("field", builder, terms, true, false);
        FieldData[] fields = new FieldData[]
        {
            field
        };
        FieldInfos fieldInfos = builder.Finish();
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Codec codec = Codec.GetDefault();
        Org.Apache.Lucene.Index.SegmentInfo si = new Org.Apache.Lucene.Index.SegmentInfo(dir, Version.LATEST, Version.LATEST, SEGMENT, 10000, false, false, codec, Collections.EmptyMap(), StringHelper.RandomId(), new Dictionary(), null);
        this.Write(si, fieldInfos, dir, fields);
        FieldsProducer reader = codec.PostingsFormat().FieldsProducer(new SegmentReadState(dir, si, fieldInfos, NewIOContext(Random())));
        IEnumerator<string> fieldsEnum = reader.GetEnumerator();
        string fieldName = fieldsEnum.Next();
        AssertNotNull(fieldName);
        Terms terms2 = reader.Terms(fieldName);
        AssertNotNull(terms2);
        Org.Apache.Lucene.Index.TermsEnum termsEnum = terms2.GetEnumerator();
        PostingsEnum postingsEnum = null;
        for (int i = 0; i < NUM_TERMS; i++)
        {
            BytesRef term = termsEnum.Next();
            AssertNotNull(term);
            AssertEquals(terms[i].text2, term.Utf8ToString());
            // do this twice to stress test the codec's reuse, ie,
            // make sure it properly fully resets (rewinds) its
            // internal state:
            for (int iter = 0; iter < 2; iter++)
            {
                postingsEnum = TestUtil.Docs(Random(), termsEnum, postingsEnum, PostingsEnum.NONE);
                AssertEquals(terms[i].docs[0], postingsEnum.NextDoc());
                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postingsEnum.NextDoc());
            }
        }

        AssertNull(termsEnum.Next());
        for (int i = 0; i < NUM_TERMS; i++)
        {
            AssertEquals(termsEnum.SeekCeil(new BytesRef(terms[i].text2)), TermsEnum.SeekStatus.FOUND);
        }

        AssertFalse(fieldsEnum.HasNext());
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandomPostings()
    {
        FieldInfos.Builder builder = new FieldInfos.Builder(new FieldInfos.FieldNumbers(null, null));
        FieldData[] fields = new FieldData[NUM_FIELDS];
        for (int i = 0; i < NUM_FIELDS; i++)
        {
            bool omitTF = 0 == (i % 3);
            bool storePayloads = 1 == (i % 3);
            fields[i] = new FieldData(fieldNames[i], builder, this.MakeRandomTerms(omitTF, storePayloads), omitTF, storePayloads);
        }

        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        FieldInfos fieldInfos = builder.Finish();
        if (VERBOSE)
        {
            System.@out.Println("TEST: now write postings");
        }

        Codec codec = Codec.GetDefault();
        Org.Apache.Lucene.Index.SegmentInfo si = new Org.Apache.Lucene.Index.SegmentInfo(dir, Version.LATEST, Version.LATEST, SEGMENT, 10000, false, false, codec, Collections.EmptyMap(), StringHelper.RandomId(), new Dictionary(), null);
        this.Write(si, fieldInfos, dir, fields);
        if (VERBOSE)
        {
            System.@out.Println("TEST: now read postings");
        }

        FieldsProducer terms = codec.PostingsFormat().FieldsProducer(new SegmentReadState(dir, si, fieldInfos, NewIOContext(Random())));
        Verify[] threads = new Verify[NUM_TEST_THREADS - 1];
        for (int i = 0; i < NUM_TEST_THREADS - 1; i++)
        {
            threads[i] = new Verify(si, fields, terms);
            threads[i].SetDaemon(true);
            threads[i].Start();
        }

        new Verify(si, fields, terms).Run();
        for (int i = 0; i < NUM_TEST_THREADS - 1; i++)
        {
            threads[i].Join();
            if (!(!threads[i].failed))
                Debug.Fail("!threads[i].failed");
        }

        terms.Dispose();
        dir.Dispose();
    }

    private class Verify : ThreadWrapper
    {
        internal readonly Fields termsDict;
        internal readonly FieldData[] fields;
        internal volatile bool failed;
        internal Verify(Org.Apache.Lucene.Index.SegmentInfo si, FieldData[] fields, Fields termsDict)
        {
            this.fields = fields;
            this.termsDict = termsDict;
        }

        public virtual void Run()
        {
            try
            {
                this._run();
            }
            catch (Exception t)
            {
                failed = true;
                throw new Exception(t);
            }
        }

        private void VerifyDocs(int[] docs, PositionData[][] positions, PostingsEnum postingsEnum, bool doPos)
        {
            for (int i = 0; i < docs.Length; i++)
            {
                int doc = postingsEnum.NextDoc();
                AssertTrue(doc != DocIdSetIterator.NO_MORE_DOCS);
                AssertEquals(docs[i], doc);
                if (doPos)
                {
                    this.VerifyPositions(positions[i], postingsEnum);
                }
            }

            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postingsEnum.NextDoc());
        }

        private void VerifyPositions(PositionData[] positions, PostingsEnum posEnum)
        {
            for (int i = 0; i < positions.Length; i++)
            {
                int pos = posEnum.NextPosition();
                AssertEquals(positions[i].pos, pos);
                if (positions[i].payload != null)
                {
                    AssertNotNull(posEnum.GetPayload());
                    if (Random().NextInt(3) < 2)
                    {
                        // Verify the payload bytes
                        BytesRef otherPayload = posEnum.GetPayload();
                        AssertTrue("expected=" + positions[i].payload.ToString() + " got=" + otherPayload.ToString(), positions[i].payload.Equals(otherPayload));
                    }
                }
                else
                {
                    AssertNull(posEnum.GetPayload());
                }
            }
        }

        public virtual void _run()
        {
            for (int iter = 0; iter < NUM_TEST_ITER; iter++)
            {
                FieldData field = fields[Random().NextInt(fields.Length)];
                Org.Apache.Lucene.Index.TermsEnum termsEnum = termsDict.Terms(field.fieldInfo.name).GetEnumerator();
                int upto = 0;
                // Test straight enum of the terms:
                while (true)
                {
                    BytesRef term = termsEnum.Next();
                    if (term == null)
                    {
                        break;
                    }

                    BytesRef expected = new BytesRef(field.terms[upto++].text2);
                    AssertTrue("expected=" + expected + " vs actual " + term, expected.BytesEquals(term));
                }

                AssertEquals(upto, field.terms.Length);
                // Test random seek:
                TermData term = field.terms[Random().NextInt(field.terms.Length)];
                TermsEnum.SeekStatus status = termsEnum.SeekCeil(new BytesRef(term.text2));
                AssertEquals(status, TermsEnum.SeekStatus.FOUND);
                AssertEquals(term.docs.Length, termsEnum.DocFreq());
                if (field.omitTF)
                {
                    this.VerifyDocs(term.docs, term.positions, TestUtil.Docs(Random(), termsEnum, null, PostingsEnum.NONE), false);
                }
                else
                {
                    this.VerifyDocs(term.docs, term.positions, termsEnum.Postings(null, PostingsEnum.ALL), true);
                }

                // Test random seek by ord:
                int idx = Random().NextInt(field.terms.Length);
                term = field.terms[idx];
                bool success = false;
                try
                {
                    termsEnum.SeekExact(idx);
                    success = true;
                }
                catch (NotSupportedException uoe)
                {
                }

                if (success)
                {
                    AssertEquals(status, TermsEnum.SeekStatus.FOUND);
                    AssertTrue(termsEnum.Term().BytesEquals(new BytesRef(term.text2)));
                    AssertEquals(term.docs.Length, termsEnum.DocFreq());
                    if (field.omitTF)
                    {
                        this.VerifyDocs(term.docs, term.positions, TestUtil.Docs(Random(), termsEnum, null, PostingsEnum.NONE), false);
                    }
                    else
                    {
                        this.VerifyDocs(term.docs, term.positions, termsEnum.Postings(null, PostingsEnum.ALL), true);
                    }
                }

                // Test seek to non-existent terms:
                if (VERBOSE)
                {
                    System.@out.Println("TEST: seek non-exist terms");
                }

                for (int i = 0; i < 100; i++)
                {
                    string text2 = TestUtil.RandomUnicodeString(Random()) + ".";
                    status = termsEnum.SeekCeil(new BytesRef(text2));
                    AssertTrue(status == TermsEnum.SeekStatus.NOT_FOUND || status == TermsEnum.SeekStatus.END);
                }

                // Seek to each term, backwards:
                if (VERBOSE)
                {
                    System.@out.Println("TEST: seek terms backwards");
                }

                for (int i = field.terms.Length - 1; i >= 0; i--)
                {
                    AssertEquals(Thread.CurrentThread().GetName() + ": field=" + field.fieldInfo.name + " term=" + field.terms[i].text2, TermsEnum.SeekStatus.FOUND, termsEnum.SeekCeil(new BytesRef(field.terms[i].text2)));
                    AssertEquals(field.terms[i].docs.Length, termsEnum.DocFreq());
                }

                // Seek to each term by ord, backwards
                for (int i = field.terms.Length - 1; i >= 0; i--)
                {
                    try
                    {
                        termsEnum.SeekExact(i);
                        AssertEquals(field.terms[i].docs.Length, termsEnum.DocFreq());
                        AssertTrue(termsEnum.Term().BytesEquals(new BytesRef(field.terms[i].text2)));
                    }
                    catch (NotSupportedException uoe)
                    {
                    }
                }

                // Seek to non-existent empty-string term
                status = termsEnum.SeekCeil(new BytesRef(""));
                AssertNotNull(status);
                // assertEquals(TermsEnum.SeekStatus.NOT_FOUND, status);
                // Make sure we're now pointing to first term
                AssertTrue(termsEnum.Term().BytesEquals(new BytesRef(field.terms[0].text2)));
                // Test docs enum
                termsEnum.SeekCeil(new BytesRef(""));
                upto = 0;
                do
                {
                    term = field.terms[upto];
                    if (Random().NextInt(3) == 1)
                    {
                        PostingsEnum postings;
                        if (!field.omitTF)
                        {
                            // TODO: we should randomize which postings features are available, but
                            // need to coordinate this with the checks below that rely on such features
                            postings = termsEnum.Postings(null, PostingsEnum.ALL);
                        }
                        else
                        {
                            postings = TestUtil.Docs(Random(), termsEnum, null, PostingsEnum.FREQS);
                        }

                        AssertNotNull(postings);
                        int upto2 = -1;
                        bool ended = false;
                        while (upto2 < term.docs.Length - 1)
                        {
                            // Maybe skip:
                            int left = term.docs.Length - upto2;
                            int doc;
                            if (Random().NextInt(3) == 1 && left >= 1)
                            {
                                int inc = 1 + Random().NextInt(left - 1);
                                upto2 += inc;
                                if (Random().NextInt(2) == 1)
                                {
                                    doc = postings.Advance(term.docs[upto2]);
                                    AssertEquals(term.docs[upto2], doc);
                                }
                                else
                                {
                                    doc = postings.Advance(1 + term.docs[upto2]);
                                    if (doc == DocIdSetIterator.NO_MORE_DOCS)
                                    {
                                        // skipped past last doc
                                        if (!(upto2 == term.docs.Length - 1))
                                            Debug.Fail("upto2==term.docs.length-1");
                                        ended = true;
                                        break;
                                    }
                                    else
                                    {
                                        // skipped to next doc
                                        if (!(upto2 < term.docs.Length - 1))
                                            Debug.Fail("upto2<term.docs.length-1");
                                        if (doc >= term.docs[1 + upto2])
                                        {
                                            upto2++;
                                        }
                                    }
                                }
                            }
                            else
                            {
                                doc = postings.NextDoc();
                                AssertTrue(doc != -1);
                                upto2++;
                            }

                            AssertEquals(term.docs[upto2], doc);
                            if (!field.omitTF)
                            {
                                AssertEquals(term.positions[upto2].Length, postings.Freq());
                                if (Random().NextInt(2) == 1)
                                {
                                    this.VerifyPositions(term.positions[upto2], postings);
                                }
                            }
                        }

                        if (!ended)
                        {
                            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings.NextDoc());
                        }
                    }

                    upto++;
                }
                while (termsEnum.Next() != null);
                AssertEquals(upto, field.terms.Length);
            }
        }
    }

    private class DataFields : Fields
    {
        private readonly FieldData[] fields;
        public DataFields(FieldData[] fields)
        {
            // already sorted:
            this.fields = fields;
        }

        public override IEnumerator<string> GetEnumerator()
        {
            return new AnonymousIEnumerator(this);
        }

        private sealed class AnonymousIEnumerator : IEnumerator<string>
        {
            internal int upto = -1;
            public bool HasNext()
            {
                return upto + 1 < this.pclass.fields.length;
            }

            public string Next()
            {
                upto++;
                return this.pclass.fields[upto].fieldInfo.name;
            }

            public void Remove()
            {
                throw new NotSupportedException();
            }

            string System.Collections.Generic.IEnumerator<string>.Current
            {
                get
                {
                    throw new NotImplementedException();
                }
            }

            public bool MoveNext()
            {
                throw new NotImplementedException();
            }

            public void Reset()
            {
                throw new NotImplementedException();
            }

            object System.Collections.IEnumerator.Current
            {
                get
                {
                    throw new NotImplementedException();
                }
            }

            public void Dispose()
            {
                throw new NotImplementedException();
            }

            private readonly DataFields pclass;
            public AnonymousIEnumerator(DataFields pclass)
            {
                this.pclass = pclass;
            }
        }

        public override Terms Terms(string field)
        {
            // Slow linear search:
            foreach (FieldData fieldData in fields)
            {
                if (fieldData.fieldInfo.name.Equals(field))
                {
                    return new DataTerms(fieldData);
                }
            }

            return null;
        }

        public override int Size()
        {
            return fields.Length;
        }
    }

    private class DataTerms : Terms
    {
        internal readonly FieldData fieldData;
        public DataTerms(FieldData fieldData)
        {
            this.fieldData = fieldData;
        }

        public override Org.Apache.Lucene.Index.TermsEnum GetEnumerator()
        {
            return new DataTermsEnum(fieldData);
        }

        public override long Size()
        {
            throw new NotSupportedException();
        }

        public override long GetSumTotalTermFreq()
        {
            throw new NotSupportedException();
        }

        public override long GetSumDocFreq()
        {
            throw new NotSupportedException();
        }

        public override int GetDocCount()
        {
            throw new NotSupportedException();
        }

        public override bool HasFreqs()
        {
            return fieldData.fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS) >= 0;
        }

        public override bool HasOffsets()
        {
            return fieldData.fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS) >= 0;
        }

        public override bool HasPositions()
        {
            return fieldData.fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) >= 0;
        }

        public override bool HasPayloads()
        {
            return fieldData.fieldInfo.HasPayloads();
        }
    }

    private class DataTermsEnum : BaseTermsEnum
    {
        internal readonly FieldData fieldData;
        private int upto = -1;
        public DataTermsEnum(FieldData fieldData)
        {
            this.fieldData = fieldData;
        }

        public override BytesRef Next()
        {
            upto++;
            if (upto == fieldData.terms.Length)
            {
                return null;
            }

            return Term();
        }

        public override BytesRef Term()
        {
            return fieldData.terms[upto].text;
        }

        public override Org.Apache.Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef text)
        {
            // Stupid linear impl:
            for (int i = 0; i < fieldData.terms.Length; i++)
            {
                int cmp = fieldData.terms[i].text.CompareTo(text);
                if (cmp == 0)
                {
                    upto = i;
                    return SeekStatus.FOUND;
                }
                else if (cmp > 0)
                {
                    upto = i;
                    return SeekStatus.NOT_FOUND;
                }
            }

            return SeekStatus.END;
        }

        public override void SeekExact(long ord)
        {
            throw new NotSupportedException();
        }

        public override long Ord()
        {
            throw new NotSupportedException();
        }

        public override int DocFreq()
        {
            throw new NotSupportedException();
        }

        public override long TotalTermFreq()
        {
            throw new NotSupportedException();
        }

        public override PostingsEnum Postings(PostingsEnum reuse, int flags)
        {
            return new DataPostingsEnum(fieldData.terms[upto]);
        }

        public override ImpactsEnum Impacts(int flags)
        {
            throw new NotSupportedException();
        }
    }

    private class DataPostingsEnum : PostingsEnum
    {
        internal readonly TermData termData;
        internal int docUpto = -1;
        internal int posUpto;
        public DataPostingsEnum(TermData termData)
        {
            this.termData = termData;
        }

        public override long Cost()
        {
            throw new NotSupportedException();
        }

        public override int NextDoc()
        {
            docUpto++;
            if (docUpto == termData.docs.Length)
            {
                return NO_MORE_DOCS;
            }

            posUpto = -1;
            return DocID();
        }

        public override int DocID()
        {
            return termData.docs[docUpto];
        }

        public override int Advance(int target)
        {
            // Slow linear impl:
            NextDoc();
            while (DocID() < target)
            {
                NextDoc();
            }

            return DocID();
        }

        public override int Freq()
        {
            return termData.positions[docUpto].Length;
        }

        public override int NextPosition()
        {
            posUpto++;
            return termData.positions[docUpto][posUpto].pos;
        }

        public override BytesRef GetPayload()
        {
            return termData.positions[docUpto][posUpto].payload;
        }

        public override int StartOffset()
        {
            throw new NotSupportedException();
        }

        public override int EndOffset()
        {
            throw new NotSupportedException();
        }
    }

    private void Write(Org.Apache.Lucene.Index.SegmentInfo si, FieldInfos fieldInfos, Org.Apache.Lucene.Store.Directory dir, FieldData[] fields)
    {
        Codec codec = si.GetCodec();
        SegmentWriteState state = new SegmentWriteState(InfoStream.GetDefault(), dir, si, fieldInfos, null, NewIOContext(Random()));
        DummyArrays.Sort(fields);
        FieldsConsumer consumer = codec.PostingsFormat().FieldsConsumer(state);
        NormsProducer fakeNorms = new AnonymousNormsProducer();
        bool success = false;
        try
        {
            consumer.Write(new DataFields(fields), fakeNorms);
            success = true;
        }
        finally
        {
            if (success)
            {
                IOUtils.Dispose(consumer);
            }
            else
            {
                IOUtils.CloseWhileHandlingException(consumer);
            }
        }
    }

    private sealed class AnonymousNumericDocValues : NumericDocValues
    {
        internal int doc = -1;
        public override int NextDoc()
        {
            return Advance(doc + 1);
        }

        public override int DocID()
        {
            return doc;
        }

        public override long Cost()
        {
            return si.MaxDoc();
        }

        public override int Advance(int target)
        {
            if (target >= si.MaxDoc())
            {
                return doc = NO_MORE_DOCS;
            }
            else
            {
                return doc = target;
            }
        }

        public override bool AdvanceExact(int target)
        {
            doc = target;
            return true;
        }

        public override long LongValue()
        {
            return 1;
        }
    }

    private sealed class AnonymousNormsProducer : NormsProducer
    {
        public override void Dispose()
        {
        }

        public override NumericDocValues GetNorms(FieldInfo field)
        {
            return new AnonymousNumericDocValues();
        }

        public override void CheckIntegrity()
        {
        }
    }

    public virtual void TestDocsOnlyFreq()
    {
        // tests that when fields are indexed with DOCS_ONLY, the Codec
        // returns 1 in docsEnum.freq()
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Random random = Random();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(random)));
        // we don't need many documents to assert this, but don't use one document either
        int numDocs = AtLeast(random, 50);
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("f", "doc", Store.NO));
            writer.AddDocument(doc);
        }

        writer.Dispose();
        Term term = new Term("f", new BytesRef("doc"));
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        foreach (LeafReaderContext ctx in reader.Leaves())
        {
            PostingsEnum de = ctx.Reader().Postings(term);
            while (de.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
            {
                AssertEquals("wrong freq for doc " + de.DocID(), 1, de.Freq());
            }
        }

        reader.Dispose();
        dir.Dispose();
    }
}