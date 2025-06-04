using static Lucene.Search.DocIdSetIterator;
using Lucene.Document;
using static Lucene.Index.IndexWriterConfig;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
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

namespace Lucene.Index;
[LuceneTestCase.SuppressCodecs("SimpleText")]
public class TestDirectoryReader : LuceneTestCase
{
    public virtual void TestDocument()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Document.Document doc1 = new Lucene.Document.Document();
        Lucene.Document.Document doc2 = new Lucene.Document.Document();
        DocHelper.SetupDoc(doc1);
        DocHelper.SetupDoc(doc2);
        DocHelper.WriteDoc(Random(), dir, doc1);
        DocHelper.WriteDoc(Random(), dir, doc2);
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        AssertTrue(reader != null);
        AssertTrue(reader is StandardDirectoryReader);
        StoredFields storedFields = reader.StoredFields();
        Lucene.Document.Document newDoc1 = storedFields.Document(0);
        AssertTrue(newDoc1 != null);
        AssertTrue(DocHelper.NumFields(newDoc1) == DocHelper.NumFields(doc1) - DocHelper.unstored.Count);
        Lucene.Document.Document newDoc2 = storedFields.Document(1);
        AssertTrue(newDoc2 != null);
        AssertTrue(DocHelper.NumFields(newDoc2) == DocHelper.NumFields(doc2) - DocHelper.unstored.Count);
        Terms vector = reader.TermVectors()[0].Terms(DocHelper.TEXT_FIELD_2_KEY);
        AssertNotNull(vector);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestMultiTermDocs()
    {
        Lucene.Store.Directory ramDir1 = NewDirectory();
        AddDoc(Random(), ramDir1, "test foo", true);
        Lucene.Store.Directory ramDir2 = NewDirectory();
        AddDoc(Random(), ramDir2, "test blah", true);
        Lucene.Store.Directory ramDir3 = NewDirectory();
        AddDoc(Random(), ramDir3, "test wow", true);
        IndexReader[] readers1 = new IndexReader[]
        {
            DirectoryReader.Open(ramDir1),
            DirectoryReader.Open(ramDir3)
        };
        IndexReader[] readers2 = new IndexReader[]
        {
            DirectoryReader.Open(ramDir1),
            DirectoryReader.Open(ramDir2),
            DirectoryReader.Open(ramDir3)
        };
        MultiReader mr2 = new MultiReader(readers1);
        MultiReader mr3 = new MultiReader(readers2);
        // test mixing up TermDocs and TermEnums from different readers.
        Lucene.Index.TermsEnum te2 = MultiTerms.GetTerms(mr2, "body").GetEnumerator();
        te2.SeekCeil(new BytesRef("wow"));
        PostingsEnum td = TestUtil.Docs(Random(), mr2, "body", te2.Term(), null, 0);
        Lucene.Index.TermsEnum te3 = MultiTerms.GetTerms(mr3, "body").GetEnumerator();
        te3.SeekCeil(new BytesRef("wow"));
        td = TestUtil.Docs(Random(), te3, td, 0);
        int ret = 0;
        // This should blow up if we forget to check that the TermEnum is from the same
        // reader as the TermDocs.
        while (td.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
            ret += td.DocID();
        // really a dummy assert to ensure that we got some docs and to ensure that
        // nothing is eliminated by hotspot
        AssertTrue(ret > 0);
        readers1[0].Dispose();
        readers1[1].Dispose();
        readers2[0].Dispose();
        readers2[1].Dispose();
        readers2[2].Dispose();
        ramDir1.Dispose();
        ramDir2.Dispose();
        ramDir3.Dispose();
    }

    private void AddDoc(Random random, Lucene.Store.Directory ramDir1, string s, bool create)
    {
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(ramDir1, NewIndexWriterConfig(new MockAnalyzer(random)).SetOpenMode(create ? OpenMode.CREATE : OpenMode.APPEND));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("body", s, Field.Store.NO));
        iw.AddDocument(doc);
        iw.Dispose();
    }

    public virtual void TestIsCurrent()
    {
        Lucene.Store.Directory d = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(d, NewIndexWriterConfig(new MockAnalyzer(Random())));
        AddDocumentWithFields(writer);
        writer.Dispose();
        // set up reader:
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(d);
        AssertTrue(reader.IsCurrent());
        // modify index by adding another document:
        writer = new Lucene.Index.IndexWriter(d, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
        AddDocumentWithFields(writer);
        writer.Dispose();
        AssertFalse(reader.IsCurrent());
        // re-create index:
        writer = new Lucene.Index.IndexWriter(d, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE));
        AddDocumentWithFields(writer);
        writer.Dispose();
        AssertFalse(reader.IsCurrent());
        reader.Dispose();
        d.Dispose();
    }

    /// <summary>
    /// Tests the IndexReader.getFieldNames implementation
    /// </summary>
    /// <exception cref = "Exception">on error</exception>
    public virtual void TestGetFieldNames()
    {
        Lucene.Store.Directory d = NewDirectory();
        // set up writer
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(d, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        FieldType customType3 = new FieldType();
        customType3.SetStored(true);
        doc.Add(new StringField("keyword", "test1", Field.Store.YES));
        doc.Add(new TextField("text", "test1", Field.Store.YES));
        doc.Add(new Lucene.Document.Field("unindexed", "test1", customType3));
        doc.Add(new TextField("unstored", "test1", Field.Store.NO));
        writer.AddDocument(doc);
        writer.Dispose();
        // set up reader
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(d);
        FieldInfos fieldInfos = FieldInfos.GetMergedFieldInfos(reader);
        AssertNotNull(fieldInfos.FieldInfo("keyword"));
        AssertNotNull(fieldInfos.FieldInfo("text"));
        AssertNotNull(fieldInfos.FieldInfo("unindexed"));
        AssertNotNull(fieldInfos.FieldInfo("unstored"));
        reader.Dispose();
        // add more documents
        writer = new Lucene.Index.IndexWriter(d, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetMergePolicy(NewLogMergePolicy()));
        // want to get some more segments here
        int mergeFactor = ((LogMergePolicy)(writer.GetConfig().GetMergePolicy())).GetMergeFactor();
        for (int i = 0; i < 5 * mergeFactor; i++)
        {
            doc = new Lucene.Document.Document();
            doc.Add(new StringField("keyword", "test1", Field.Store.YES));
            doc.Add(new TextField("text", "test1", Field.Store.YES));
            doc.Add(new Lucene.Document.Field("unindexed", "test1", customType3));
            doc.Add(new TextField("unstored", "test1", Field.Store.NO));
            writer.AddDocument(doc);
        }

        // new fields are in some different segments (we hope)
        for (int i = 0; i < 5 * mergeFactor; i++)
        {
            doc = new Lucene.Document.Document();
            doc.Add(new StringField("keyword2", "test1", Field.Store.YES));
            doc.Add(new TextField("text2", "test1", Field.Store.YES));
            doc.Add(new Lucene.Document.Field("unindexed2", "test1", customType3));
            doc.Add(new TextField("unstored2", "test1", Field.Store.NO));
            writer.AddDocument(doc);
        }

        FieldType customType5 = new FieldType(TextField.TYPE_STORED);
        customType5.SetStoreTermVectors(true);
        FieldType customType6 = new FieldType(TextField.TYPE_STORED);
        customType6.SetStoreTermVectors(true);
        customType6.SetStoreTermVectorOffsets(true);
        FieldType customType7 = new FieldType(TextField.TYPE_STORED);
        customType7.SetStoreTermVectors(true);
        customType7.SetStoreTermVectorPositions(true);
        FieldType customType8 = new FieldType(TextField.TYPE_STORED);
        customType8.SetStoreTermVectors(true);
        customType8.SetStoreTermVectorOffsets(true);
        customType8.SetStoreTermVectorPositions(true);
        for (int i = 0; i < 5 * mergeFactor; i++)
        {
            doc = new Lucene.Document.Document();
            doc.Add(new TextField("tvnot", "tvnot", Field.Store.YES));
            doc.Add(new Lucene.Document.Field("termvector", "termvector", customType5));
            doc.Add(new Lucene.Document.Field("tvoffset", "tvoffset", customType6));
            doc.Add(new Lucene.Document.Field("tvposition", "tvposition", customType7));
            doc.Add(new Lucene.Document.Field("tvpositionoffset", "tvpositionoffset", customType8));
            writer.AddDocument(doc);
        }

        writer.Dispose();
        // verify fields again
        reader = DirectoryReader.Open(d);
        fieldInfos = FieldInfos.GetMergedFieldInfos(reader);
        ICollection<string> allFieldNames = new HashSet<string>();
        ICollection<string> indexedFieldNames = new HashSet<string>();
        ICollection<string> notIndexedFieldNames = new HashSet<string>();
        ICollection<string> tvFieldNames = new HashSet<string>();
        foreach (FieldInfo fieldInfo in fieldInfos)
        {
            string name = fieldInfo.name;
            allFieldNames.Add(name);
            if (fieldInfo.GetIndexOptions() != IndexOptions.NONE)
            {
                indexedFieldNames.Add(name);
            }
            else
            {
                notIndexedFieldNames.Add(name);
            }

            if (fieldInfo.HasTermVectors())
            {
                tvFieldNames.Add(name);
            }
        }

        AssertTrue(allFieldNames.Contains("keyword"));
        AssertTrue(allFieldNames.Contains("text"));
        AssertTrue(allFieldNames.Contains("unindexed"));
        AssertTrue(allFieldNames.Contains("unstored"));
        AssertTrue(allFieldNames.Contains("keyword2"));
        AssertTrue(allFieldNames.Contains("text2"));
        AssertTrue(allFieldNames.Contains("unindexed2"));
        AssertTrue(allFieldNames.Contains("unstored2"));
        AssertTrue(allFieldNames.Contains("tvnot"));
        AssertTrue(allFieldNames.Contains("termvector"));
        AssertTrue(allFieldNames.Contains("tvposition"));
        AssertTrue(allFieldNames.Contains("tvoffset"));
        AssertTrue(allFieldNames.Contains("tvpositionoffset"));
        // verify that only indexed fields were returned
        // 6 original + the 5 termvector fields
        AssertEquals(11, indexedFieldNames.Count);
        AssertTrue(indexedFieldNames.Contains("keyword"));
        AssertTrue(indexedFieldNames.Contains("text"));
        AssertTrue(indexedFieldNames.Contains("unstored"));
        AssertTrue(indexedFieldNames.Contains("keyword2"));
        AssertTrue(indexedFieldNames.Contains("text2"));
        AssertTrue(indexedFieldNames.Contains("unstored2"));
        AssertTrue(indexedFieldNames.Contains("tvnot"));
        AssertTrue(indexedFieldNames.Contains("termvector"));
        AssertTrue(indexedFieldNames.Contains("tvposition"));
        AssertTrue(indexedFieldNames.Contains("tvoffset"));
        AssertTrue(indexedFieldNames.Contains("tvpositionoffset"));
        // verify that only unindexed fields were returned
        // the following fields
        AssertEquals(2, notIndexedFieldNames.Count);
        AssertTrue(notIndexedFieldNames.Contains("unindexed"));
        AssertTrue(notIndexedFieldNames.Contains("unindexed2"));
        // verify index term vector fields
        // 4 field has term vector only
        AssertEquals(tvFieldNames.ToString(), 4, tvFieldNames.Count);
        AssertTrue(tvFieldNames.Contains("termvector"));
        reader.Dispose();
        d.Dispose();
    }

    public virtual void TestTermVectors()
    {
        Lucene.Store.Directory d = NewDirectory();
        // set up writer
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(d, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()));
        // want to get some more segments here
        // new termvector fields
        int mergeFactor = ((LogMergePolicy)(writer.GetConfig().GetMergePolicy())).GetMergeFactor();
        FieldType customType5 = new FieldType(TextField.TYPE_STORED);
        customType5.SetStoreTermVectors(true);
        FieldType customType6 = new FieldType(TextField.TYPE_STORED);
        customType6.SetStoreTermVectors(true);
        customType6.SetStoreTermVectorOffsets(true);
        FieldType customType7 = new FieldType(TextField.TYPE_STORED);
        customType7.SetStoreTermVectors(true);
        customType7.SetStoreTermVectorPositions(true);
        FieldType customType8 = new FieldType(TextField.TYPE_STORED);
        customType8.SetStoreTermVectors(true);
        customType8.SetStoreTermVectorOffsets(true);
        customType8.SetStoreTermVectorPositions(true);
        for (int i = 0; i < 5 * mergeFactor; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new TextField("tvnot", "one two two three three three", Field.Store.YES));
            doc.Add(new Lucene.Document.Field("termvector", "one two two three three three", customType5));
            doc.Add(new Lucene.Document.Field("tvoffset", "one two two three three three", customType6));
            doc.Add(new Lucene.Document.Field("tvposition", "one two two three three three", customType7));
            doc.Add(new Lucene.Document.Field("tvpositionoffset", "one two two three three three", customType8));
            writer.AddDocument(doc);
        }

        writer.Dispose();
        d.Dispose();
    }

    internal virtual void AssertTermDocsCount(string msg, IndexReader reader, Term term, int expected)
    {
        PostingsEnum tdocs = TestUtil.Docs(Random(), reader, term.Field(), new BytesRef(term.Text()), null, 0);
        int count = 0;
        if (tdocs != null)
        {
            while (tdocs.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
            {
                count++;
            }
        }

        AssertEquals(msg + ", count mismatch", expected, count);
    }

    public virtual void TestBinaryFields()
    {
        Lucene.Store.Directory dir = NewDirectory();
        byte[] bin1 = new byte[]
        {
            0,
            1,
            2,
            3,
            4,
            5,
            6,
            7,
            8,
            9
        };
        byte[] bin2 = new byte[]
        {
            10,
            9,
            8,
            7,
            6,
            5,
            4,
            3,
            2,
            1,
            0
        };
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()));
        for (int i = 0; i < 10; i++)
        {
            AddDoc(writer, "document number " + (i + 1));
            AddDocumentWithFields(writer);
            AddDocumentWithDifferentFields(writer);
            AddDocumentWithTermVectorFields(writer);
        }

        writer.Dispose();
        writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetMergePolicy(NewLogMergePolicy()));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StoredField("bin1", bin1));
        doc.Add(new StoredField("bin2", new StoredFieldDataInput(new ByteArrayDataInput(bin2))));
        doc.Add(new TextField("junk", "junk text", Field.Store.NO));
        writer.AddDocument(doc);
        writer.Dispose();
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        Lucene.Document.Document doc2 = reader.StoredFields().Document(reader.MaxDoc() - 1);
        IndexableField[] fields = doc2.GetFields("bin1");
        AssertNotNull(fields);
        AssertEquals(1, fields.Length);
        IndexableField b1 = fields[0];
        AssertTrue(b1.BinaryValue() != null);
        BytesRef bytesRef1 = b1.BinaryValue();
        AssertEquals(bin1.Length, bytesRef1.length);
        for (int i = 0; i < bin1.Length; i++)
        {
            AssertEquals(bin1[i], bytesRef1.bytes[i + bytesRef1.offset]);
        }

        fields = doc2.GetFields("bin2");
        AssertNotNull(fields);
        AssertEquals(1, fields.Length);
        IndexableField b2 = fields[0];
        AssertTrue(b2.BinaryValue() != null);
        BytesRef bytesRef2 = b2.BinaryValue();
        AssertEquals(bin2.Length, bytesRef2.length);
        for (int i = 0; i < bin2.Length; i++)
        {
            AssertEquals(bin2[i], bytesRef2.bytes[i + bytesRef2.offset]);
        }

        reader.Dispose();
        writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetMergePolicy(NewLogMergePolicy()));
        writer.ForceMerge(1);
        writer.Dispose();
        reader = DirectoryReader.Open(dir);
        doc2 = reader.StoredFields().Document(reader.MaxDoc() - 1);
        fields = doc2.GetFields("bin1");
        AssertNotNull(fields);
        AssertEquals(1, fields.Length);
        b1 = fields[0];
        AssertTrue(b1.BinaryValue() != null);
        bytesRef1 = b1.BinaryValue();
        AssertEquals(bin1.Length, bytesRef1.length);
        for (int i = 0; i < bin1.Length; i++)
        {
            AssertEquals(bin1[i], bytesRef1.bytes[i + bytesRef1.offset]);
        }

        fields = doc2.GetFields("bin2");
        AssertNotNull(fields);
        AssertEquals(1, fields.Length);
        b2 = fields[0];
        bytesRef2 = b2.BinaryValue();
        AssertEquals(bin2.Length, bytesRef2.length);
        for (int i = 0; i < bin2.Length; i++)
        {
            AssertEquals(bin2[i], bytesRef2.bytes[i + bytesRef2.offset]);
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestFilesOpenClose()
    {
        // Create initial data set
        System.IO.FileSystemInfo dirFile = CreateTempDir("TestIndexReader.testFilesOpenClose");
        Lucene.Store.Directory dir = NewFSDirectory(dirFile);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        AddDoc(writer, "test");
        writer.Dispose();
        dir.Dispose();
        // Try to erase the data - this ensures that the writer closed all files
        IOUtils.Rm(dirFile);
        dir = NewFSDirectory(dirFile);
        // Now create the data set again, just as before
        writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE));
        AddDoc(writer, "test");
        writer.Dispose();
        dir.Dispose();
        // Now open existing directory and test that reader closes all files
        dir = NewFSDirectory(dirFile);
        Lucene.Index.DirectoryReader reader1 = DirectoryReader.Open(dir);
        reader1.Dispose();
        dir.Dispose();
        // The following will fail if reader did not close
        // all files
        IOUtils.Rm(dirFile);
    }

    public virtual void TestOpenReaderAfterDelete()
    {
        System.IO.FileSystemInfo dirFile = CreateTempDir("deletetest");
        BaseDirectoryWrapper dir = NewFSDirectory(dirFile);
        // we will hit NoSuchFileException in MDW since we nuked it!
        dir.SetCheckIndexOnClose(false);
        ExpectThrowsAnyOf<Exception>(DummyArrays.AsList(typeof(FileNotFoundException), typeof(System.IO.FileNotFoundException)), (() => DirectoryReader.Open(dir)));
        IOUtils.Rm(dirFile);
        // Make sure we still get a CorruptIndexException (not NPE):
        ExpectThrowsAnyOf<Exception>(DummyArrays.AsList(typeof(FileNotFoundException), typeof(System.IO.FileNotFoundException)), (() => DirectoryReader.Open(dir)));
        dir.Dispose();
    }

    internal static void AddDocumentWithFields(Lucene.Index.IndexWriter writer)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        FieldType customType3 = new FieldType();
        customType3.SetStored(true);
        doc.Add(NewStringField("keyword", "test1", Field.Store.YES));
        doc.Add(NewTextField("text", "test1", Field.Store.YES));
        doc.Add(NewField("unindexed", "test1", customType3));
        doc.Add(new TextField("unstored", "test1", Field.Store.NO));
        writer.AddDocument(doc);
    }

    internal static void AddDocumentWithDifferentFields(Lucene.Index.IndexWriter writer)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        FieldType customType3 = new FieldType();
        customType3.SetStored(true);
        doc.Add(NewStringField("keyword2", "test1", Field.Store.YES));
        doc.Add(NewTextField("text2", "test1", Field.Store.YES));
        doc.Add(NewField("unindexed2", "test1", customType3));
        doc.Add(new TextField("unstored2", "test1", Field.Store.NO));
        writer.AddDocument(doc);
    }

    internal static void AddDocumentWithTermVectorFields(Lucene.Index.IndexWriter writer)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        FieldType customType5 = new FieldType(TextField.TYPE_STORED);
        customType5.SetStoreTermVectors(true);
        FieldType customType6 = new FieldType(TextField.TYPE_STORED);
        customType6.SetStoreTermVectors(true);
        customType6.SetStoreTermVectorOffsets(true);
        FieldType customType7 = new FieldType(TextField.TYPE_STORED);
        customType7.SetStoreTermVectors(true);
        customType7.SetStoreTermVectorPositions(true);
        FieldType customType8 = new FieldType(TextField.TYPE_STORED);
        customType8.SetStoreTermVectors(true);
        customType8.SetStoreTermVectorOffsets(true);
        customType8.SetStoreTermVectorPositions(true);
        doc.Add(NewTextField("tvnot", "tvnot", Field.Store.YES));
        doc.Add(NewField("termvector", "termvector", customType5));
        doc.Add(NewField("tvoffset", "tvoffset", customType6));
        doc.Add(NewField("tvposition", "tvposition", customType7));
        doc.Add(NewField("tvpositionoffset", "tvpositionoffset", customType8));
        writer.AddDocument(doc);
    }

    internal static void AddDoc(Lucene.Index.IndexWriter writer, string value)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("content", value, Field.Store.NO));
        writer.AddDocument(doc);
    }

    // TODO: maybe this can reuse the logic of test dueling codecs?
    public static void AssertIndexEquals(Lucene.Index.DirectoryReader index1, Lucene.Index.DirectoryReader index2)
    {
        AssertEquals("IndexReaders have different values for numDocs.", index1.NumDocs(), index2.NumDocs());
        AssertEquals("IndexReaders have different values for maxDoc.", index1.MaxDoc(), index2.MaxDoc());
        AssertEquals("Only one IndexReader has deletions.", index1.HasDeletions(), index2.HasDeletions());
        AssertEquals("Single segment test differs.", index1.Leaves().Count == 1, index2.Leaves().Count == 1);
        // check field names
        FieldInfos fieldInfos1 = FieldInfos.GetMergedFieldInfos(index1);
        FieldInfos fieldInfos2 = FieldInfos.GetMergedFieldInfos(index2);
        AssertEquals("IndexReaders have different numbers of fields.", fieldInfos1.Count(), fieldInfos2.Count());
        int numFields = fieldInfos1.Count();
        for (int fieldID = 0; fieldID < numFields; fieldID++)
        {
            FieldInfo fieldInfo1 = fieldInfos1.FieldInfo(fieldID);
            FieldInfo fieldInfo2 = fieldInfos2.FieldInfo(fieldID);
            AssertEquals("Different field names.", fieldInfo1.name, fieldInfo2.name);
        }

        // check norms
        foreach (FieldInfo fieldInfo in fieldInfos1)
        {
            string curField = fieldInfo.name;
            NumericDocValues norms1 = MultiDocValues.GetNormValues(index1, curField);
            NumericDocValues norms2 = MultiDocValues.GetNormValues(index2, curField);
            if (norms1 != null && norms2 != null)
            {
                // todo: generalize this (like TestDuelingCodecs assert)
                while (true)
                {
                    int docID = norms1.NextDoc();
                    AssertEquals(docID, norms2.NextDoc());
                    if (docID == NO_MORE_DOCS)
                    {
                        break;
                    }

                    AssertEquals("Norm different for doc " + docID + " and field '" + curField + "'.", norms1.LongValue(), norms2.LongValue());
                }
            }
            else
            {
                AssertNull(norms1);
                AssertNull(norms2);
            }
        }

        // check deletions
        Bits liveDocs1 = MultiBits.GetLiveDocs(index1);
        Bits liveDocs2 = MultiBits.GetLiveDocs(index2);
        for (int i = 0; i < index1.MaxDoc(); i++)
        {
            AssertEquals("Doc " + i + " only deleted in one index.", liveDocs1 == null || !liveDocs1[i], liveDocs2 == null || !liveDocs2[i]);
        }

        // check stored fields
        StoredFields storedFields1 = index1.StoredFields();
        StoredFields storedFields2 = index2.StoredFields();
        for (int i = 0; i < index1.MaxDoc(); i++)
        {
            if (liveDocs1 == null || liveDocs1[i])
            {
                Lucene.Document.Document doc1 = storedFields1.Document(i);
                Lucene.Document.Document doc2 = storedFields2.Document(i);
                IList<IndexableField> field1 = doc1.GetFields();
                IList<IndexableField> field2 = doc2.GetFields();
                AssertEquals("Different numbers of fields for doc " + i + ".", field1.Count, field2.Count);
                IEnumerator<IndexableField> itField1 = field1.GetEnumerator();
                IEnumerator<IndexableField> itField2 = field2.GetEnumerator();
                while (itField1.MoveNext())
                {
                    Lucene.Document.Field curField1 = (Lucene.Document.Field)(itField1.Current);
                    Lucene.Document.Field curField2 = (Lucene.Document.Field)(itField2.Next());
                    AssertEquals("Different fields names for doc " + i + ".", curField1.Name(), curField2.Name());
                    AssertEquals("Different field values for doc " + i + ".", curField1.StringValue(), curField2.StringValue());
                }
            }
        }

        // check dictionary and posting lists
        TreeSet<string> fields1 = new TreeSet<string>(FieldInfos.GetIndexedFields(index1));
        TreeSet<string> fields2 = new TreeSet<string>(FieldInfos.GetIndexedFields(index2));
        IEnumerator<string> fenum2 = fields2.GetEnumerator();
        foreach (string field1 in fields1)
        {
            AssertEquals("Different fields", field1, fenum2.Next());
            Terms terms1 = MultiTerms.GetTerms(index1, field1);
            if (terms1 == null)
            {
                AssertNull(MultiTerms.GetTerms(index2, field1));
                continue;
            }

            Lucene.Index.TermsEnum enum1 = terms1.GetEnumerator();
            Terms terms2 = MultiTerms.GetTerms(index2, field1);
            AssertNotNull(terms2);
            Lucene.Index.TermsEnum enum2 = terms2.GetEnumerator();
            while (enum1.Next() != null)
            {
                AssertEquals("Different terms", enum1.Term(), enum2.Next());
                PostingsEnum tp1 = enum1.Postings(null, PostingsEnum.ALL);
                PostingsEnum tp2 = enum2.Postings(null, PostingsEnum.ALL);
                while (tp1.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
                {
                    AssertTrue(tp2.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
                    AssertEquals("Different doc id in postinglist of term " + enum1.Term() + ".", tp1.DocID(), tp2.DocID());
                    AssertEquals("Different term frequencies in postinglist of term " + enum1.Term() + ".", tp1.Freq(), tp2.Freq());
                    for (int i = 0; i < tp1.Freq(); i++)
                    {
                        AssertEquals("Different positions in postinglist of term " + enum1.Term() + ".", tp1.NextPosition(), tp2.NextPosition());
                    }
                }
            }
        }

        AssertFalse(fenum2.MoveNext());
    }

    public virtual void TestGetIndexCommit()
    {
        Lucene.Store.Directory d = NewDirectory();
        // set up writer
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(d, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy(10)));
        for (int i = 0; i < 27; i++)
            AddDocumentWithFields(writer);
        writer.Dispose();
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(d);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(d);
        IndexCommit c = r.GetIndexCommit();
        AssertEquals(sis.GetSegmentsFileName(), c.GetSegmentsFileName());
        AssertEquals(c, r.GetIndexCommit());
        // Change the index
        writer = new Lucene.Index.IndexWriter(d, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy(10)));
        for (int i = 0; i < 7; i++)
            AddDocumentWithFields(writer);
        writer.Dispose();
        Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
        AssertNotNull(r2);
        AssertNotEquals(c, r2.GetIndexCommit());
        AssertNotEquals(1, r2.GetIndexCommit().GetSegmentCount());
        r2.Dispose();
        writer = new Lucene.Index.IndexWriter(d, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
        writer.ForceMerge(1);
        writer.Dispose();
        r2 = DirectoryReader.OpenIfChanged(r);
        AssertNotNull(r2);
        AssertNull(DirectoryReader.OpenIfChanged(r2));
        AssertEquals(1, r2.GetIndexCommit().GetSegmentCount());
        r.Dispose();
        r2.Dispose();
        d.Dispose();
    }

    public virtual void TestGetIndexCommitWithExecutorService()
    {
        Lucene.Store.Directory d = NewDirectory();
        ExecutorService executorService = Executors.NewFixedThreadPool(4, new NamedThreadFactory("TestDirectoryReader"));
        try
        {
            // set up writer
            Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(d, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy(10)));
            for (int i = 0; i < 27; i++)
                AddDocumentWithFields(writer);
            writer.Dispose();
            SegmentInfos sis = SegmentInfos.ReadLatestCommit(d);
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(d);
            IndexCommit c = r.GetIndexCommit();
            AssertEquals(sis.GetSegmentsFileName(), c.GetSegmentsFileName());
            AssertEquals(c, r.GetIndexCommit());
            // Change the index
            writer = new Lucene.Index.IndexWriter(d, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy(10)));
            for (int i = 0; i < 7; i++)
                AddDocumentWithFields(writer);
            writer.Dispose();
            Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(r, executorService);
            AssertNotNull(r2);
            AssertNotEquals(c, r2.GetIndexCommit());
            AssertNotEquals(1, r2.GetIndexCommit().GetSegmentCount());
            r2.Dispose();
            writer = new Lucene.Index.IndexWriter(d, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
            writer.ForceMerge(1);
            writer.Dispose();
            r2 = DirectoryReader.OpenIfChanged(r, executorService);
            AssertNotNull(r2);
            AssertNull(DirectoryReader.OpenIfChanged(r2, executorService));
            AssertEquals(1, r2.GetIndexCommit().GetSegmentCount());
            r.Dispose();
            r2.Dispose();
        }
        finally
        {
            executorService.Shutdown();
            d.Dispose();
        }
    }

    internal static Lucene.Document.Document CreateDocument(string id)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_STORED);
        customType.SetTokenized(false);
        customType.SetOmitNorms(true);
        doc.Add(NewField("id", id, customType));
        return doc;
    }

    // LUCENE-1468 -- make sure on attempting to open an
    // DirectoryReader on a non-existent directory, you get a
    // good exception
    public virtual void TestNoDir()
    {
        System.IO.FileSystemInfo tempDir = CreateTempDir("doesnotexist");
        Lucene.Store.Directory dir = NewFSDirectory(tempDir);
        ExpectThrows<IndexNotFoundException>(typeof(IndexNotFoundException), (() => DirectoryReader.Open(dir)));
        dir.Dispose();
    }

    public virtual void TestNoDirWithExecutor()
    {
        System.IO.DirectoryInfo tempDir = CreateTempDir("doesnotexist");
        Lucene.Store.Directory dir = NewFSDirectory(tempDir);
        ExecutorService executorService = Executors.NewFixedThreadPool(4, new NamedThreadFactory("TestDirectoryReader"));
        try
        {
            ExpectThrows(typeof(IndexNotFoundException), (() => DirectoryReader.Open(dir, executorService)));
        }
        finally
        {
            dir.Dispose();
            executorService.Shutdown();
        }
    }

    // LUCENE-1509
    public virtual void TestNoDupCommitFileNames()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2));
        writer.AddDocument(CreateDocument("a"));
        writer.AddDocument(CreateDocument("a"));
        writer.AddDocument(CreateDocument("a"));
        writer.Dispose();
        ICollection<IndexCommit> commits = DirectoryReader.ListCommits(dir);
        foreach (IndexCommit commit in commits)
        {
            ICollection<string> files = commit.GetFileNames();
            HashSet<string> seen = new HashSet<string>();
            foreach (string fileName in files)
            {
                AssertFalse("file " + fileName + " was duplicated", seen.Contains(fileName));
                seen.Add(fileName);
            }
        }

        dir.Dispose();
    }

    // LUCENE-1586: getUniqueTermCount
    public virtual void TestUniqueTermCount()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("field", "a b c d e f g h i j k l m n o p q r s t u v w x y z", Field.Store.NO));
        doc.Add(NewTextField("number", "0 1 2 3 4 5 6 7 8 9", Field.Store.NO));
        writer.AddDocument(doc);
        writer.AddDocument(doc);
        writer.Commit();
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        LeafReader r1 = GetOnlyLeafReader(r);
        AssertEquals(26, r1.Terms("field").Size());
        AssertEquals(10, r1.Terms("number").Size());
        writer.AddDocument(doc);
        writer.Commit();
        Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
        AssertNotNull(r2);
        r.Dispose();
        foreach (LeafReaderContext s in r2.Leaves())
        {
            AssertEquals(26, s.Reader().Terms("field").Size());
            AssertEquals(10, s.Reader().Terms("number").Size());
        }

        r2.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    // LUCENE-2046
    public virtual void TestPrepareCommitIsCurrent()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        writer.Commit();
        Lucene.Document.Document doc = new Lucene.Document.Document();
        writer.AddDocument(doc);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        AssertTrue(r.IsCurrent());
        writer.AddDocument(doc);
        writer.PrepareCommit();
        AssertTrue(r.IsCurrent());
        Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
        AssertNull(r2);
        writer.Commit();
        AssertFalse(r.IsCurrent());
        writer.Dispose();
        r.Dispose();
        dir.Dispose();
    }

    // LUCENE-2753
    public virtual void TestListCommits()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null).SetIndexDeletionPolicy(new SnapshotDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy())));
        SnapshotDeletionPolicy sdp = (SnapshotDeletionPolicy)(writer.GetConfig().GetIndexDeletionPolicy());
        writer.AddDocument(new Lucene.Document.Document());
        writer.Commit();
        sdp.Snapshot();
        writer.AddDocument(new Lucene.Document.Document());
        writer.Commit();
        sdp.Snapshot();
        writer.AddDocument(new Lucene.Document.Document());
        writer.Commit();
        sdp.Snapshot();
        writer.Dispose();
        long currentGen = 0;
        foreach (IndexCommit ic in DirectoryReader.ListCommits(dir))
        {
            AssertTrue("currentGen=" + currentGen + " commitGen=" + ic.GetGeneration(), currentGen < ic.GetGeneration());
            currentGen = ic.GetGeneration();
        }

        dir.Dispose();
    }

    // Make sure totalTermFreq works correctly in the terms
    // dict cache
    public virtual void TestTotalTermFreqCached()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Lucene.Document.Document d = new Lucene.Document.Document();
        d.Add(NewTextField("f", "a a b", Field.Store.NO));
        writer.AddDocument(d);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(writer);
        writer.Dispose();
        try
        {
            // Make sure codec impls totalTermFreq (eg PreFlex doesn't)
            Assume.AssumeTrue(r.TotalTermFreq(new Term("f", new BytesRef("b"))) != -1);
            AssertEquals(1, r.TotalTermFreq(new Term("f", new BytesRef("b"))));
            AssertEquals(2, r.TotalTermFreq(new Term("f", new BytesRef("a"))));
            AssertEquals(1, r.TotalTermFreq(new Term("f", new BytesRef("b"))));
        }
        finally
        {
            r.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestGetSumDocFreq()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Lucene.Document.Document d = new Lucene.Document.Document();
        d.Add(NewTextField("f", "a", Field.Store.NO));
        writer.AddDocument(d);
        d = new Lucene.Document.Document();
        d.Add(NewTextField("f", "b", Field.Store.NO));
        writer.AddDocument(d);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(writer);
        writer.Dispose();
        try
        {
            // Make sure codec impls getSumDocFreq (eg PreFlex doesn't)
            Assume.AssumeTrue(r.GetSumDocFreq("f") != -1);
            AssertEquals(2, r.GetSumDocFreq("f"));
        }
        finally
        {
            r.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestGetDocCount()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Lucene.Document.Document d = new Lucene.Document.Document();
        d.Add(NewTextField("f", "a", Field.Store.NO));
        writer.AddDocument(d);
        d = new Lucene.Document.Document();
        d.Add(NewTextField("f", "a", Field.Store.NO));
        writer.AddDocument(d);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(writer);
        writer.Dispose();
        try
        {
            // Make sure codec impls getSumDocFreq (eg PreFlex doesn't)
            Assume.AssumeTrue(r.GetDocCount("f") != -1);
            AssertEquals(2, r.GetDocCount("f"));
        }
        finally
        {
            r.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestGetSumTotalTermFreq()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Lucene.Document.Document d = new Lucene.Document.Document();
        d.Add(NewTextField("f", "a b b", Field.Store.NO));
        writer.AddDocument(d);
        d = new Lucene.Document.Document();
        d.Add(NewTextField("f", "a a b", Field.Store.NO));
        writer.AddDocument(d);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(writer);
        writer.Dispose();
        try
        {
            // Make sure codec impls getSumDocFreq (eg PreFlex doesn't)
            Assume.AssumeTrue(r.GetSumTotalTermFreq("f") != -1);
            AssertEquals(6, r.GetSumTotalTermFreq("f"));
        }
        finally
        {
            r.Dispose();
            dir.Dispose();
        }
    }

    // LUCENE-2474
    public virtual void TestReaderFinishedListener()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()));
        ((LogMergePolicy)(writer.GetConfig().GetMergePolicy())).SetMergeFactor(3);
        writer.AddDocument(new Lucene.Document.Document());
        writer.Commit();
        writer.AddDocument(new Lucene.Document.Document());
        writer.Commit();
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        int[] closeCount = new int[1];
        IndexReader.ClosedListener listener = ((_) => closeCount[0]++);
        reader.GetReaderCacheHelper().AddClosedListener(listener);
        reader.Dispose();
        // Close the top reader, it's the only one that should be closed
        AssertEquals(1, closeCount[0]);
        writer.Dispose();
        Lucene.Index.DirectoryReader reader2 = DirectoryReader.Open(dir);
        reader2.GetReaderCacheHelper().AddClosedListener(listener);
        closeCount[0] = 0;
        reader2.Dispose();
        AssertEquals(1, closeCount[0]);
        dir.Dispose();
    }

    public virtual void TestOOBDocID()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        writer.AddDocument(new Lucene.Document.Document());
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(writer);
        writer.Dispose();
        r.StoredFields().Document(0);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => r.StoredFields().Document(1)));
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestTryIncRef()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        writer.AddDocument(new Lucene.Document.Document());
        writer.Commit();
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        AssertTrue(r.TryIncRef());
        r.DecRef();
        r.Dispose();
        AssertFalse(r.TryIncRef());
        writer.Dispose();
        dir.Dispose();
    }

    [SuppressForbidden(reason: "Thread sleep")]
    public virtual void TestStressTryIncRef()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        writer.AddDocument(new Lucene.Document.Document());
        writer.Commit();
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        int numThreads = AtLeast(2);
        IncThread[] threads = new IncThread[numThreads];
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new IncThread(r, Random());
            threads[i].Start();
        }

        Thread.Sleep(100);
        AssertTrue(r.TryIncRef());
        r.DecRef();
        r.Dispose();
        foreach (IncThread thread in threads)
        {
            thread.Join();
            AssertNull(thread.failed);
        }

        AssertFalse(r.TryIncRef());
        writer.Dispose();
        dir.Dispose();
    }

    internal class IncThread : ThreadWrapper
    {
        internal readonly IndexReader toInc;
        internal readonly Random random;
        internal Exception failed;
        internal IncThread(IndexReader toInc, Random random)
        {
            this.toInc = toInc;
            this.random = random;
        }

        public override void Run()
        {
            try
            {
                while (toInc.TryIncRef())
                {
                    AssertFalse(toInc.HasDeletions());
                    toInc.DecRef();
                }

                AssertFalse(toInc.TryIncRef());
            }
            catch (Exception e)
            {
                failed = e;
            }
        }
    }

    public virtual void TestLoadCertainFields()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewStringField("field1", "foobar", Field.Store.YES));
        doc.Add(NewStringField("field2", "foobaz", Field.Store.YES));
        writer.AddDocument(doc);
        Lucene.Index.DirectoryReader r = writer.GetReader();
        writer.Dispose();
        HashSet<string> fieldsToLoad = new HashSet<string>();
        AssertEquals(0, r.StoredFields().Document(0, fieldsToLoad).GetFields().Count);
        fieldsToLoad.Add("field1");
        Lucene.Document.Document doc2 = r.StoredFields().Document(0, fieldsToLoad);
        AssertEquals(1, doc2.GetFields().Count);
        AssertEquals("foobar", doc2["field1"]);
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestIndexExistsOnNonExistentDirectory()
    {
        System.IO.FileSystemInfo tempDir = CreateTempDir("testIndexExistsOnNonExistentDirectory");
        Lucene.Store.Directory dir = NewFSDirectory(tempDir);
        AssertFalse(DirectoryReader.IndexExists(dir));
        dir.Dispose();
    }

    public virtual void TestOpenWithInvalidMinCompatVersion()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewStringField("field1", "foobar", Field.Store.YES));
            doc.Add(NewStringField("field2", "foobaz", Field.Store.YES));
            writer.AddDocument(doc);
            writer.Commit();
            IndexCommit commit = DirectoryReader.ListCommits(dir)[0];
            ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => DirectoryReader.Open(commit, -1, null)));
            DirectoryReader.Open(commit, Random().NextInt(Util.Version.LATEST.major + 1), null).Dispose();
        }
    }

    public virtual void TestOpenWithExecutorService()
    {
        Lucene.Store.Directory dir = NewDirectory();
        CreateMultiSegmentIndex(dir, 5);
        ExecutorService executor = Executors.NewFixedThreadPool(1, new NamedThreadFactory("TestDirectoryReader"));
        try
        {
            Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir, executor);
            AssertNotNull(reader);
            AssertTrue(reader.NumDocs() > 0);
            reader.Dispose();
        }
        finally
        {
            executor.Shutdown();
            dir.Dispose();
        }
    }

    public virtual void TestOpenWithLeafSorterAndExecutor()
    {
        Lucene.Store.Directory dir = NewDirectory();
        CreateMultiSegmentIndex(dir, 3);
        ExecutorService executor = Executors.NewFixedThreadPool(1, new NamedThreadFactory("TestDirectoryReader"));
        IComparer<LeafReader> sorter = ((r1, r2) => Integer.Compare(r1.NumDocs(), r2.NumDocs()));
        try
        {
            Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir, sorter, executor);
            AssertNotNull(reader);
            reader.Dispose();
        }
        finally
        {
            executor.Shutdown();
            dir.Dispose();
        }
    }

    public virtual void TestOpenCommitWithExecutor()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        writer.AddDocument(doc);
        writer.Commit();
        writer.Dispose();
        IndexCommit commit = DirectoryReader.ListCommits(dir)[0];
        ExecutorService executor = Executors.NewFixedThreadPool(1, new NamedThreadFactory("TestDirectoryReader"));
        try
        {
            Lucene.Index.DirectoryReader reader = DirectoryReader.Open(commit, executor);
            AssertNotNull(reader);
            AssertEquals(1, reader.NumDocs());
            reader.Dispose();
        }
        finally
        {
            executor.Shutdown();
            dir.Dispose();
        }
    }

    public virtual void TestOpenCommitWithMinVersionAndExecutor()
    {
        Lucene.Store.Directory dir = NewDirectory();
        CreateMultiSegmentIndex(dir, 3);
        ExecutorService executor = Executors.NewFixedThreadPool(1, new NamedThreadFactory("TestDirectoryReader"));
        IComparer<LeafReader> sorter = ((r1, r2) => Integer.Compare(r1.NumDocs(), r2.NumDocs()));
        try
        {
            using (Lucene.Index.DirectoryReader baseReader = DirectoryReader.Open(dir))
            {
                IndexCommit commit = baseReader.GetIndexCommit();
                Lucene.Index.DirectoryReader reader = DirectoryReader.Open(commit, Version.MIN_SUPPORTED_MAJOR, sorter, executor);
                AssertNotNull(reader);
                AssertEquals(baseReader.NumDocs(), reader.NumDocs());
                reader.Dispose();
            }
        }
        finally
        {
            executor.Shutdown();
            dir.Dispose();
        }
    }

    public virtual void TestNullExecutorService()
    {
        Lucene.Store.Directory dir = NewDirectory();
        CreateMultiSegmentIndex(dir, 3);
        // Should work fine with null executor (fallback to sequential)
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir, (ExecutorService)(null));
        AssertNotNull(reader);
        AssertTrue(reader.NumDocs() > 0);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestExecutorServiceExceptionHandling()
    {
        Lucene.Store.Directory dir = NewDirectory();
        CreateMultiSegmentIndex(dir, 3);
        // Test with shutdown executor
        ExecutorService executor = Executors.NewFixedThreadPool(1, new NamedThreadFactory("TestDirectoryReader"));
        executor.Shutdown();
        ExpectThrows(typeof(Exception), (() =>
        {
            DirectoryReader.Open(dir, executor);
        }));
        dir.Dispose();
    }

    public virtual void TestExecutorServicePartialFailure()
    {
        Lucene.Store.Directory dir = NewDirectory();
        CreateMultiSegmentIndex(dir, 3);
        // Create an executor that fails on the second task but succeeds on others
        ExecutorService executor = CreateExecutorServiceThatFailsOneTask();
        try
        {
            ExpectThrows(typeof(Exception), (() =>
            {
                DirectoryReader.Open(dir, executor);
            }));
        }
        finally
        {
            executor.Shutdown();
            dir.Dispose();
        }
    }

    private ExecutorService CreateExecutorServiceThatFailsOneTask()
    {
        return new AnonymousExecutorService();
    }

    private sealed class AnonymousExecutorService : ExecutorService
    {
        private int taskCount = 0;
        private readonly ExecutorService @delegate = Executors.NewFixedThreadPool(2, new NamedThreadFactory("TestDirectoryReader"));
        public Future<T> Submit<T>(Callable<T> task)
        {
            taskCount++;
            if (taskCount == 2)
            {
                // Second task fails
                CompletableFuture<T> future = new CompletableFuture();
                future.CompleteExceptionally(new Exception(new System.IO.IOException("Simulated failure on segment")));
                return future;
            }
            else
            {
                // Other tasks succeed normally
                return @delegate.Submit(task);
            }
        }

        public void Shutdown()
        {
            @delegate.Shutdown();
        }

        public IList<Runnable> ShutdownNow()
        {
            return @delegate.ShutdownNow();
        }

        public bool IsShutdown()
        {
            return @delegate.IsShutdown();
        }

        public bool IsTerminated()
        {
            return @delegate.IsTerminated();
        }

        public bool AwaitTermination(long timeout, TimeUnit unit)
        {
            return @delegate.AwaitTermination(timeout, unit);
        }

        public Future<object> Submit(Runnable task)
        {
            return @delegate.Submit(task);
        }

        public IList<Future<T>> InvokeAll<T>(Collection<Callable<T>> tasks)
        {
            return @delegate.InvokeAll(tasks);
        }

        public IList<Future<T>> InvokeAll<T>(Collection<Callable<T>> tasks, long timeout, TimeUnit unit)
        {
            return @delegate.InvokeAll(tasks, timeout, unit);
        }

        public T InvokeAny<T>(Collection<Callable<T>> tasks)
        {
            return @delegate.InvokeAny(tasks);
        }

        public T InvokeAny<T>(Collection<Callable<T>> tasks, long timeout, TimeUnit unit)
        {
            return @delegate.InvokeAny(tasks, timeout, unit);
        }

        public Future<T> Submit<T>(Runnable task, T result)
        {
            return @delegate.Submit(task, result);
        }

        public void Execute(Runnable command)
        {
            @delegate.Execute(command);
        }
    }

    private void CreateMultiSegmentIndex(Lucene.Store.Directory dir, int numSegments)
    {
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMaxBufferedDocs(2).SetMergePolicy(NoMergePolicy.INSTANCE));
        for (int i = 0; i < numSegments; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewStringField("id", String.ValueOf(i), Field.Store.YES));
            doc.Add(NewTextField("content", "segment " + i + " content", Field.Store.YES));
            writer.AddDocument(doc);
            // Force new segment
            writer.Commit();
        }

        writer.Dispose();
    }
}
