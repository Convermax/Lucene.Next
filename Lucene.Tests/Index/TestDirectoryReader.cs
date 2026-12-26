using Lucene.Documents;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Search.DocIdSetIterator;

namespace Lucene.Index;

[LuceneTestCase.SuppressCodecs("SimpleText")]
public class TestDirectoryReader : LuceneTestCase
{
    public virtual void TestDocument()
    {
        Directory dir = NewDirectory();
        Document doc1 = new Document();
        Document doc2 = new Document();
        DocHelper.SetupDoc(doc1);
        DocHelper.SetupDoc(doc2);
        DocHelper.WriteDoc(Random(), dir, doc1);
        DocHelper.WriteDoc(Random(), dir, doc2);
        DirectoryReader reader = DirectoryReader.Open(dir);
        AssertTrue(reader != null);
        AssertTrue(reader is StandardDirectoryReader);
        StoredFields storedFields = reader.GetStoredFields();
        Document newDoc1 = storedFields.GetDocument(0);
        AssertTrue(newDoc1 != null);
        AssertTrue(DocHelper.NumFields(newDoc1) == DocHelper.NumFields(doc1) - DocHelper.unstored.Count);
        Document newDoc2 = storedFields.GetDocument(1);
        AssertTrue(newDoc2 != null);
        AssertTrue(DocHelper.NumFields(newDoc2) == DocHelper.NumFields(doc2) - DocHelper.unstored.Count);
        Terms vector = reader.GetTermVectors()[0].GetTerms(DocHelper.TextField2Key);
        AssertNotNull(vector);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestMultiTermDocs()
    {
        Directory ramDir1 = NewDirectory();
        AddDoc(Random(), ramDir1, "test foo", true);
        Directory ramDir2 = NewDirectory();
        AddDoc(Random(), ramDir2, "test blah", true);
        Directory ramDir3 = NewDirectory();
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
        TermsEnum te2 = MultiTerms.GetTerms(mr2, "body").GetIterator();
        te2.SeekCeil(new BytesRef("wow"));
        PostingsEnum td = TestUtil.Docs(Random(), mr2, "body", te2.Term, null, 0);
        TermsEnum te3 = MultiTerms.GetTerms(mr3, "body").GetIterator();
        te3.SeekCeil(new BytesRef("wow"));
        td = TestUtil.Docs(Random(), te3, td, 0);
        int ret = 0;
        // This should blow up if we forget to check that the TermEnum is from the same
        // reader as the TermDocs.
        while (td.NextDoc() != DocIdSetIterator.NoMoreDocs)
            ret += td.DocID;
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

    private void AddDoc(Random random, Directory ramDir1, string s, bool create)
    {
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(random));
        iwc.OpenMode = create ? OpenMode.Create : OpenMode.Append;
        IndexWriter iw = new IndexWriter(ramDir1, iwc);
        Document doc = new Document();
        doc.Add(NewTextField("body", s, Field.Store.No));
        iw.AddDocument(doc);
        iw.Dispose();
    }

    public virtual void TestIsCurrent()
    {
        Directory d = NewDirectory();
        IndexWriter writer = new IndexWriter(d, NewIndexWriterConfig(new MockAnalyzer(Random())));
        AddDocumentWithFields(writer);
        writer.Dispose();
        // set up reader:
        DirectoryReader reader = DirectoryReader.Open(d);
        AssertTrue(reader.IsCurrent());
        // modify index by adding another document:
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.OpenMode = OpenMode.Append;
        writer = new IndexWriter(d, iwc);
        AddDocumentWithFields(writer);
        writer.Dispose();
        AssertFalse(reader.IsCurrent());
        // re-create index:
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.OpenMode = OpenMode.Create;
        writer = new IndexWriter(d, iwc1);
        AddDocumentWithFields(writer);
        writer.Dispose();
        AssertFalse(reader.IsCurrent());
        reader.Dispose();
        d.Dispose();
    }

    /// <summary>
    /// Tests the IndexReader.getFieldNames implementation
    /// </summary>
    /// <exception cref="Exception">on error</exception>
    public virtual void TestGetFieldNames()
    {
        Directory d = NewDirectory();
        // set up writer
        IndexWriter writer = new IndexWriter(d, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        FieldType customType3 = new FieldType();
        customType3.IsStored = true;
        doc.Add(new StringField("keyword", "test1", Field.Store.Yes));
        doc.Add(new TextField("text", "test1", Field.Store.Yes));
        doc.Add(new Field("unindexed", "test1", customType3));
        doc.Add(new TextField("unstored", "test1", Field.Store.No));
        writer.AddDocument(doc);
        writer.Dispose();
        // set up reader
        DirectoryReader reader = DirectoryReader.Open(d);
        FieldInfos fieldInfos = FieldInfos.GetMergedFieldInfos(reader);
        AssertNotNull(fieldInfos.GetFieldInfo("keyword"));
        AssertNotNull(fieldInfos.GetFieldInfo("text"));
        AssertNotNull(fieldInfos.GetFieldInfo("unindexed"));
        AssertNotNull(fieldInfos.GetFieldInfo("unstored"));
        reader.Dispose();
        // add more documents
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.OpenMode = OpenMode.Append;
        iwc.MergePolicy = NewLogMergePolicy();
        writer = new IndexWriter(d, iwc);
        // want to get some more segments here
        int mergeFactor = ((LogMergePolicy)writer.Config.MergePolicy).MergeFactor;
        for (int i = 0; i < 5 * mergeFactor; i++)
        {
            doc = new Document();
            doc.Add(new StringField("keyword", "test1", Field.Store.Yes));
            doc.Add(new TextField("text", "test1", Field.Store.Yes));
            doc.Add(new Field("unindexed", "test1", customType3));
            doc.Add(new TextField("unstored", "test1", Field.Store.No));
            writer.AddDocument(doc);
        }

        // new fields are in some different segments (we hope)
        for (int i = 0; i < 5 * mergeFactor; i++)
        {
            doc = new Document();
            doc.Add(new StringField("keyword2", "test1", Field.Store.Yes));
            doc.Add(new TextField("text2", "test1", Field.Store.Yes));
            doc.Add(new Field("unindexed2", "test1", customType3));
            doc.Add(new TextField("unstored2", "test1", Field.Store.No));
            writer.AddDocument(doc);
        }

        FieldType customType5 = new FieldType(TextField.TypeStored);
        customType5.StoreTermVectors = true;
        FieldType customType6 = new FieldType(TextField.TypeStored);
        customType6.StoreTermVectors = true;
        customType6.StoreTermVectorOffsets = true;
        FieldType customType7 = new FieldType(TextField.TypeStored);
        customType7.StoreTermVectors = true;
        customType7.StoreTermVectorPositions = true;
        FieldType customType8 = new FieldType(TextField.TypeStored);
        customType8.StoreTermVectors = true;
        customType8.StoreTermVectorOffsets = true;
        customType8.StoreTermVectorPositions = true;
        for (int i = 0; i < 5 * mergeFactor; i++)
        {
            doc = new Document();
            doc.Add(new TextField("tvnot", "tvnot", Field.Store.Yes));
            doc.Add(new Field("termvector", "termvector", customType5));
            doc.Add(new Field("tvoffset", "tvoffset", customType6));
            doc.Add(new Field("tvposition", "tvposition", customType7));
            doc.Add(new Field("tvpositionoffset", "tvpositionoffset", customType8));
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
            string name = fieldInfo.Name;
            allFieldNames.Add(name);
            if (fieldInfo.IndexOptions != IndexOptions.None)
            {
                indexedFieldNames.Add(name);
            }
            else
            {
                notIndexedFieldNames.Add(name);
            }

            if (fieldInfo.HasTermVectors)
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
        AssertEquals(JavaText.Format(tvFieldNames), 4, tvFieldNames.Count);
        AssertTrue(tvFieldNames.Contains("termvector"));
        reader.Dispose();
        d.Dispose();
    }

    public virtual void TestTermVectors()
    {
        Directory d = NewDirectory();
        // set up writer
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = NewLogMergePolicy();
        IndexWriter writer = new IndexWriter(d, iwc);
        // want to get some more segments here
        // new termvector fields
        int mergeFactor = ((LogMergePolicy)writer.Config.MergePolicy).MergeFactor;
        FieldType customType5 = new FieldType(TextField.TypeStored);
        customType5.StoreTermVectors = true;
        FieldType customType6 = new FieldType(TextField.TypeStored);
        customType6.StoreTermVectors = true;
        customType6.StoreTermVectorOffsets = true;
        FieldType customType7 = new FieldType(TextField.TypeStored);
        customType7.StoreTermVectors = true;
        customType7.StoreTermVectorPositions = true;
        FieldType customType8 = new FieldType(TextField.TypeStored);
        customType8.StoreTermVectors = true;
        customType8.StoreTermVectorOffsets = true;
        customType8.StoreTermVectorPositions = true;
        for (int i = 0; i < 5 * mergeFactor; i++)
        {
            Document doc = new Document();
            doc.Add(new TextField("tvnot", "one two two three three three", Field.Store.Yes));
            doc.Add(new Field("termvector", "one two two three three three", customType5));
            doc.Add(new Field("tvoffset", "one two two three three three", customType6));
            doc.Add(new Field("tvposition", "one two two three three three", customType7));
            doc.Add(new Field("tvpositionoffset", "one two two three three three", customType8));
            writer.AddDocument(doc);
        }

        writer.Dispose();
        d.Dispose();
    }

    internal virtual void AssertTermDocsCount(string msg, IndexReader reader, Term term, int expected)
    {
        PostingsEnum tdocs = TestUtil.Docs(Random(), reader, term.Field, new BytesRef(term.Text), null, 0);
        int count = 0;
        if (tdocs != null)
        {
            while (tdocs.NextDoc() != DocIdSetIterator.NoMoreDocs)
            {
                count++;
            }
        }

        AssertEquals(msg + ", count mismatch", expected, count);
    }

    public virtual void TestBinaryFields()
    {
        Directory dir = NewDirectory();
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
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = NewLogMergePolicy();
        IndexWriter writer = new IndexWriter(dir, iwc);
        for (int i = 0; i < 10; i++)
        {
            AddDoc(writer, "document number " + (i + 1));
            AddDocumentWithFields(writer);
            AddDocumentWithDifferentFields(writer);
            AddDocumentWithTermVectorFields(writer);
        }

        writer.Dispose();
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.OpenMode = OpenMode.Append;
        iwc1.MergePolicy = NewLogMergePolicy();
        writer = new IndexWriter(dir, iwc1);
        Document doc = new Document();
        doc.Add(new StoredField("bin1", bin1));
        doc.Add(new StoredField("bin2", new StoredFieldDataInput(new ByteArrayDataInput(bin2))));
        doc.Add(new TextField("junk", "junk text", Field.Store.No));
        writer.AddDocument(doc);
        writer.Dispose();
        DirectoryReader reader = DirectoryReader.Open(dir);
        Document doc2 = reader.GetStoredFields().GetDocument(reader.MaxDoc - 1);
        IIndexableField[] fields = doc2.GetFields("bin1");
        AssertNotNull(fields);
        AssertEquals(1, fields.Length);
        IIndexableField b1 = fields[0];
        AssertTrue(b1.BinaryValue != null);
        BytesRef bytesRef1 = b1.BinaryValue;
        AssertEquals(bin1.Length, bytesRef1.Length);
        for (int i = 0; i < bin1.Length; i++)
        {
            AssertEquals(bin1[i], bytesRef1.Bytes[i + bytesRef1.Offset]);
        }

        fields = doc2.GetFields("bin2");
        AssertNotNull(fields);
        AssertEquals(1, fields.Length);
        IIndexableField b2 = fields[0];
        AssertTrue(b2.BinaryValue != null);
        BytesRef bytesRef2 = b2.BinaryValue;
        AssertEquals(bin2.Length, bytesRef2.Length);
        for (int i = 0; i < bin2.Length; i++)
        {
            AssertEquals(bin2[i], bytesRef2.Bytes[i + bytesRef2.Offset]);
        }

        reader.Dispose();
        IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc2.OpenMode = OpenMode.Append;
        iwc2.MergePolicy = NewLogMergePolicy();
        writer = new IndexWriter(dir, iwc2);
        writer.ForceMerge(1);
        writer.Dispose();
        reader = DirectoryReader.Open(dir);
        doc2 = reader.GetStoredFields().GetDocument(reader.MaxDoc - 1);
        fields = doc2.GetFields("bin1");
        AssertNotNull(fields);
        AssertEquals(1, fields.Length);
        b1 = fields[0];
        AssertTrue(b1.BinaryValue != null);
        bytesRef1 = b1.BinaryValue;
        AssertEquals(bin1.Length, bytesRef1.Length);
        for (int i = 0; i < bin1.Length; i++)
        {
            AssertEquals(bin1[i], bytesRef1.Bytes[i + bytesRef1.Offset]);
        }

        fields = doc2.GetFields("bin2");
        AssertNotNull(fields);
        AssertEquals(1, fields.Length);
        b2 = fields[0];
        bytesRef2 = b2.BinaryValue;
        AssertEquals(bin2.Length, bytesRef2.Length);
        for (int i = 0; i < bin2.Length; i++)
        {
            AssertEquals(bin2[i], bytesRef2.Bytes[i + bytesRef2.Offset]);
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestFilesOpenClose()
    {
        // Create initial data set
        FileSystemInfo dirFile = CreateTempDir("TestIndexReader.testFilesOpenClose");
        Directory dir = NewFSDirectory(dirFile);
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        AddDoc(writer, "test");
        writer.Dispose();
        dir.Dispose();
        // Try to erase the data - this ensures that the writer closed all files
        IOUtils.Rm(dirFile);
        dir = NewFSDirectory(dirFile);
        // Now create the data set again, just as before
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.OpenMode = OpenMode.Create;
        writer = new IndexWriter(dir, iwc);
        AddDoc(writer, "test");
        writer.Dispose();
        dir.Dispose();
        // Now open existing directory and test that reader closes all files
        dir = NewFSDirectory(dirFile);
        DirectoryReader reader1 = DirectoryReader.Open(dir);
        reader1.Dispose();
        dir.Dispose();
        // The following will fail if reader did not close
        // all files
        IOUtils.Rm(dirFile);
    }

    public virtual void TestOpenReaderAfterDelete()
    {
        FileSystemInfo dirFile = CreateTempDir("deletetest");
        BaseDirectoryWrapper dir = NewFSDirectory(dirFile);
        // we will hit NoSuchFileException in MDW since we nuked it!
        dir.SetCheckIndexOnClose(false);
        ExpectThrowsAnyOf<Exception>(Arrays.AsList(typeof(FileNotFoundException), typeof(FileNotFoundException)), () => DirectoryReader.Open(dir));
        IOUtils.Rm(dirFile);
        // Make sure we still get a CorruptIndexException (not NPE):
        ExpectThrowsAnyOf<Exception>(Arrays.AsList(typeof(FileNotFoundException), typeof(FileNotFoundException)), () => DirectoryReader.Open(dir));
        dir.Dispose();
    }

    internal static void AddDocumentWithFields(IndexWriter writer)
    {
        Document doc = new Document();
        FieldType customType3 = new FieldType();
        customType3.IsStored = true;
        doc.Add(NewStringField("keyword", "test1", Field.Store.Yes));
        doc.Add(NewTextField("text", "test1", Field.Store.Yes));
        doc.Add(NewField("unindexed", "test1", customType3));
        doc.Add(new TextField("unstored", "test1", Field.Store.No));
        writer.AddDocument(doc);
    }

    internal static void AddDocumentWithDifferentFields(IndexWriter writer)
    {
        Document doc = new Document();
        FieldType customType3 = new FieldType();
        customType3.IsStored = true;
        doc.Add(NewStringField("keyword2", "test1", Field.Store.Yes));
        doc.Add(NewTextField("text2", "test1", Field.Store.Yes));
        doc.Add(NewField("unindexed2", "test1", customType3));
        doc.Add(new TextField("unstored2", "test1", Field.Store.No));
        writer.AddDocument(doc);
    }

    internal static void AddDocumentWithTermVectorFields(IndexWriter writer)
    {
        Document doc = new Document();
        FieldType customType5 = new FieldType(TextField.TypeStored);
        customType5.StoreTermVectors = true;
        FieldType customType6 = new FieldType(TextField.TypeStored);
        customType6.StoreTermVectors = true;
        customType6.StoreTermVectorOffsets = true;
        FieldType customType7 = new FieldType(TextField.TypeStored);
        customType7.StoreTermVectors = true;
        customType7.StoreTermVectorPositions = true;
        FieldType customType8 = new FieldType(TextField.TypeStored);
        customType8.StoreTermVectors = true;
        customType8.StoreTermVectorOffsets = true;
        customType8.StoreTermVectorPositions = true;
        doc.Add(NewTextField("tvnot", "tvnot", Field.Store.Yes));
        doc.Add(NewField("termvector", "termvector", customType5));
        doc.Add(NewField("tvoffset", "tvoffset", customType6));
        doc.Add(NewField("tvposition", "tvposition", customType7));
        doc.Add(NewField("tvpositionoffset", "tvpositionoffset", customType8));
        writer.AddDocument(doc);
    }

    internal static void AddDoc(IndexWriter writer, string value)
    {
        Document doc = new Document();
        doc.Add(NewTextField("content", value, Field.Store.No));
        writer.AddDocument(doc);
    }

    // TODO: maybe this can reuse the logic of test dueling codecs?
    public static void AssertIndexEquals(DirectoryReader index1, DirectoryReader index2)
    {
        AssertEquals("IndexReaders have different values for numDocs.", index1.NumDocs, index2.NumDocs);
        AssertEquals("IndexReaders have different values for maxDoc.", index1.MaxDoc, index2.MaxDoc);
        AssertEquals("Only one IndexReader has deletions.", index1.HasDeletions, index2.HasDeletions);
        AssertEquals("Single segment test differs.", index1.Leaves.Count == 1, index2.Leaves.Count == 1);
        // check field names
        FieldInfos fieldInfos1 = FieldInfos.GetMergedFieldInfos(index1);
        FieldInfos fieldInfos2 = FieldInfos.GetMergedFieldInfos(index2);
        AssertEquals("IndexReaders have different numbers of fields.", fieldInfos1.Count(), fieldInfos2.Count());
        int numFields = fieldInfos1.Count();
        for (int fieldID = 0; fieldID < numFields; fieldID++)
        {
            FieldInfo fieldInfo1 = fieldInfos1.GetFieldInfo(fieldID);
            FieldInfo fieldInfo2 = fieldInfos2.GetFieldInfo(fieldID);
            AssertEquals("Different field names.", fieldInfo1.Name, fieldInfo2.Name);
        }

        // check norms
        foreach (FieldInfo fieldInfo in fieldInfos1)
        {
            string curField = fieldInfo.Name;
            NumericDocValues norms1 = MultiDocValues.GetNormValues(index1, curField);
            NumericDocValues norms2 = MultiDocValues.GetNormValues(index2, curField);
            if (norms1 != null && norms2 != null)
            {
                // todo: generalize this (like TestDuelingCodecs assert)
                while (true)
                {
                    int docID = norms1.NextDoc();
                    AssertEquals(docID, norms2.NextDoc());
                    if (docID == NoMoreDocs)
                    {
                        break;
                    }

                    AssertEquals("Norm different for doc " + docID + " and field '" + curField + "'.", norms1.LongValue, norms2.LongValue);
                }
            }
            else
            {
                AssertNull(norms1);
                AssertNull(norms2);
            }
        }

        // check deletions
        IBits liveDocs1 = MultiBits.GetLiveDocs(index1);
        IBits liveDocs2 = MultiBits.GetLiveDocs(index2);
        for (int i = 0; i < index1.MaxDoc; i++)
        {
            AssertEquals("Doc " + i + " only deleted in one index.", liveDocs1 == null || !liveDocs1[i], liveDocs2 == null || !liveDocs2[i]);
        }

        // check stored fields
        StoredFields storedFields1 = index1.GetStoredFields();
        StoredFields storedFields2 = index2.GetStoredFields();
        for (int i = 0; i < index1.MaxDoc; i++)
        {
            if (liveDocs1 == null || liveDocs1[i])
            {
                Document doc1 = storedFields1.GetDocument(i);
                Document doc2 = storedFields2.GetDocument(i);
                IList<IIndexableField> field1 = doc1.Fields;
                IList<IIndexableField> field2 = doc2.Fields;
                AssertEquals("Different numbers of fields for doc " + i + ".", field1.Count, field2.Count);
                IEnumerator<IIndexableField> itField1 = field1.GetEnumerator();
                IEnumerator<IIndexableField> itField2 = field2.GetEnumerator();
                while (itField1.MoveNext())
                {
                    Field curField1 = (Field)itField1.Current;
                    Field curField2 = (Field)itField2.Next();
                    AssertEquals("Different fields names for doc " + i + ".", curField1.Name, curField2.Name);
                    AssertEquals("Different field values for doc " + i + ".", curField1.StringValue, curField2.StringValue);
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

            TermsEnum enum1 = terms1.GetIterator();
            Terms terms2 = MultiTerms.GetTerms(index2, field1);
            AssertNotNull(terms2);
            TermsEnum enum2 = terms2.GetIterator();
            while (enum1.Next() != null)
            {
                AssertEquals("Different terms", enum1.Term, enum2.Next());
                PostingsEnum tp1 = enum1.GetPostings(null, PostingsEnum.All);
                PostingsEnum tp2 = enum2.GetPostings(null, PostingsEnum.All);
                while (tp1.NextDoc() != DocIdSetIterator.NoMoreDocs)
                {
                    AssertTrue(tp2.NextDoc() != DocIdSetIterator.NoMoreDocs);
                    AssertEquals("Different doc id in postinglist of term " + enum1.Term + ".", tp1.DocID, tp2.DocID);
                    AssertEquals("Different term frequencies in postinglist of term " + enum1.Term + ".", tp1.Freq, tp2.Freq);
                    for (int i = 0; i < tp1.Freq; i++)
                    {
                        AssertEquals("Different positions in postinglist of term " + enum1.Term + ".", tp1.NextPosition(), tp2.NextPosition());
                    }
                }
            }
        }

        AssertFalse(fenum2.MoveNext());
    }

    public virtual void TestGetIndexCommit()
    {
        Directory d = NewDirectory();
        // set up writer
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 2;
        iwc.MergePolicy = NewLogMergePolicy(10);
        IndexWriter writer = new IndexWriter(d, iwc);
        for (int i = 0; i < 27; i++)
            AddDocumentWithFields(writer);
        writer.Dispose();
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(d);
        DirectoryReader r = DirectoryReader.Open(d);
        IndexCommit c = r.IndexCommit;
        AssertEquals(sis.SegmentsFileName, c.SegmentsFileName);
        AssertEquals(c, r.IndexCommit);
        // Change the index
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.OpenMode = OpenMode.Append;
        iwc1.MaxBufferedDocs = 2;
        iwc1.MergePolicy = NewLogMergePolicy(10);
        writer = new IndexWriter(d, iwc1);
        for (int i = 0; i < 7; i++)
            AddDocumentWithFields(writer);
        writer.Dispose();
        DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
        AssertNotNull(r2);
        AssertNotEquals(c, r2.IndexCommit);
        AssertNotEquals(1, r2.IndexCommit.SegmentCount);
        r2.Dispose();
        IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc2.OpenMode = OpenMode.Append;
        writer = new IndexWriter(d, iwc2);
        writer.ForceMerge(1);
        writer.Dispose();
        r2 = DirectoryReader.OpenIfChanged(r);
        AssertNotNull(r2);
        AssertNull(DirectoryReader.OpenIfChanged(r2));
        AssertEquals(1, r2.IndexCommit.SegmentCount);
        r.Dispose();
        r2.Dispose();
        d.Dispose();
    }

    public virtual void TestGetIndexCommitWithExecutorService()
    {
        Directory d = NewDirectory();
        ExecutorService executorService = Executors.NewFixedThreadPool(4, new NamedThreadFactory("TestDirectoryReader"));
        try
        {
            // set up writer
            IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
            iwc.MaxBufferedDocs = 2;
            iwc.MergePolicy = NewLogMergePolicy(10);
            IndexWriter writer = new IndexWriter(d, iwc);
            for (int i = 0; i < 27; i++)
                AddDocumentWithFields(writer);
            writer.Dispose();
            SegmentInfos sis = SegmentInfos.ReadLatestCommit(d);
            DirectoryReader r = DirectoryReader.Open(d);
            IndexCommit c = r.IndexCommit;
            AssertEquals(sis.SegmentsFileName, c.SegmentsFileName);
            AssertEquals(c, r.IndexCommit);
            // Change the index
            IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
            iwc1.OpenMode = OpenMode.Append;
            iwc1.MaxBufferedDocs = 2;
            iwc1.MergePolicy = NewLogMergePolicy(10);
            writer = new IndexWriter(d, iwc1);
            for (int i = 0; i < 7; i++)
                AddDocumentWithFields(writer);
            writer.Dispose();
            DirectoryReader r2 = DirectoryReader.OpenIfChanged(r, executorService);
            AssertNotNull(r2);
            AssertNotEquals(c, r2.IndexCommit);
            AssertNotEquals(1, r2.IndexCommit.SegmentCount);
            r2.Dispose();
            IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
            iwc2.OpenMode = OpenMode.Append;
            writer = new IndexWriter(d, iwc2);
            writer.ForceMerge(1);
            writer.Dispose();
            r2 = DirectoryReader.OpenIfChanged(r, executorService);
            AssertNotNull(r2);
            AssertNull(DirectoryReader.OpenIfChanged(r2, executorService));
            AssertEquals(1, r2.IndexCommit.SegmentCount);
            r.Dispose();
            r2.Dispose();
        }
        finally
        {
            executorService.Shutdown();
            d.Dispose();
        }
    }

    internal static Document CreateDocument(string id)
    {
        Document doc = new Document();
        FieldType customType = new FieldType(TextField.TypeStored);
        customType.IsTokenized = false;
        customType.OmitNorms = true;
        doc.Add(NewField("id", id, customType));
        return doc;
    }

    // LUCENE-1468 -- make sure on attempting to open an
    // DirectoryReader on a non-existent directory, you get a
    // good exception
    public virtual void TestNoDir()
    {
        FileSystemInfo tempDir = CreateTempDir("doesnotexist");
        Directory dir = NewFSDirectory(tempDir);
        ExpectThrows<IndexNotFoundException>(typeof(IndexNotFoundException), () => DirectoryReader.Open(dir));
        dir.Dispose();
    }

    public virtual void TestNoDirWithExecutor()
    {
        FileSystemInfo tempDir = CreateTempDir("doesnotexist");
        Directory dir = NewFSDirectory(tempDir);
        ExecutorService executorService = Executors.NewFixedThreadPool(4, new NamedThreadFactory("TestDirectoryReader"));
        try
        {
            ExpectThrows(typeof(IndexNotFoundException), () => DirectoryReader.Open(dir, executorService));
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
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 2;
        IndexWriter writer = new IndexWriter(dir, iwc);
        writer.AddDocument(CreateDocument("a"));
        writer.AddDocument(CreateDocument("a"));
        writer.AddDocument(CreateDocument("a"));
        writer.Dispose();
        ICollection<IndexCommit> commits = DirectoryReader.ListCommits(dir);
        foreach (IndexCommit commit in commits)
        {
            ICollection<string> files = commit.FileNames;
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
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        doc.Add(NewTextField("field", "a b c d e f g h i j k l m n o p q r s t u v w x y z", Field.Store.No));
        doc.Add(NewTextField("number", "0 1 2 3 4 5 6 7 8 9", Field.Store.No));
        writer.AddDocument(doc);
        writer.AddDocument(doc);
        writer.Commit();
        DirectoryReader r = DirectoryReader.Open(dir);
        LeafReader r1 = GetOnlyLeafReader(r);
        AssertEquals(26, r1.GetTerms("field").Count);
        AssertEquals(10, r1.GetTerms("number").Count);
        writer.AddDocument(doc);
        writer.Commit();
        DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
        AssertNotNull(r2);
        r.Dispose();
        foreach (LeafReaderContext s in r2.Leaves)
        {
            AssertEquals(26, s.Reader.GetTerms("field").Count);
            AssertEquals(10, s.Reader.GetTerms("number").Count);
        }

        r2.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    // LUCENE-2046
    public virtual void TestPrepareCommitIsCurrent()
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        writer.Commit();
        Document doc = new Document();
        writer.AddDocument(doc);
        DirectoryReader r = DirectoryReader.Open(dir);
        AssertTrue(r.IsCurrent());
        writer.AddDocument(doc);
        writer.PrepareCommit();
        AssertTrue(r.IsCurrent());
        DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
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
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.IndexDeletionPolicy = new SnapshotDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy());
        IndexWriter writer = new IndexWriter(dir, iwc);
        SnapshotDeletionPolicy sdp = (SnapshotDeletionPolicy)writer.Config.IndexDeletionPolicy;
        writer.AddDocument(new Document());
        writer.Commit();
        sdp.Snapshot();
        writer.AddDocument(new Document());
        writer.Commit();
        sdp.Snapshot();
        writer.AddDocument(new Document());
        writer.Commit();
        sdp.Snapshot();
        writer.Dispose();
        long currentGen = 0;
        foreach (IndexCommit ic in DirectoryReader.ListCommits(dir))
        {
            AssertTrue("currentGen=" + currentGen + " commitGen=" + ic.Generation, currentGen < ic.Generation);
            currentGen = ic.Generation;
        }

        dir.Dispose();
    }

    // Make sure totalTermFreq works correctly in the terms
    // dict cache
    public virtual void TestTotalTermFreqCached()
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document d = new Document();
        d.Add(NewTextField("f", "a a b", Field.Store.No));
        writer.AddDocument(d);
        DirectoryReader r = DirectoryReader.Open(writer);
        writer.Dispose();
        try
        {
            // Make sure codec impls totalTermFreq (eg PreFlex doesn't)
            Assume.AssumeTrue(r.GetTotalTermFreq(new Term("f", new BytesRef("b"))) != -1);
            AssertEquals(1, r.GetTotalTermFreq(new Term("f", new BytesRef("b"))));
            AssertEquals(2, r.GetTotalTermFreq(new Term("f", new BytesRef("a"))));
            AssertEquals(1, r.GetTotalTermFreq(new Term("f", new BytesRef("b"))));
        }
        finally
        {
            r.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestGetSumDocFreq()
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document d = new Document();
        d.Add(NewTextField("f", "a", Field.Store.No));
        writer.AddDocument(d);
        d = new Document();
        d.Add(NewTextField("f", "b", Field.Store.No));
        writer.AddDocument(d);
        DirectoryReader r = DirectoryReader.Open(writer);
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
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document d = new Document();
        d.Add(NewTextField("f", "a", Field.Store.No));
        writer.AddDocument(d);
        d = new Document();
        d.Add(NewTextField("f", "a", Field.Store.No));
        writer.AddDocument(d);
        DirectoryReader r = DirectoryReader.Open(writer);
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
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document d = new Document();
        d.Add(NewTextField("f", "a b b", Field.Store.No));
        writer.AddDocument(d);
        d = new Document();
        d.Add(NewTextField("f", "a a b", Field.Store.No));
        writer.AddDocument(d);
        DirectoryReader r = DirectoryReader.Open(writer);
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
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = NewLogMergePolicy();
        IndexWriter writer = new IndexWriter(dir, iwc);
        ((LogMergePolicy)writer.Config.MergePolicy).MergeFactor = 3;
        writer.AddDocument(new Document());
        writer.Commit();
        writer.AddDocument(new Document());
        writer.Commit();
        DirectoryReader reader = DirectoryReader.Open(writer);
        int[] closeCount = new int[1];
        IndexReader.ClosedListener listener = (_) => closeCount[0]++;
        reader.ReaderCacheHelper.AddClosedListener(listener);
        reader.Dispose();
        // Close the top reader, it's the only one that should be closed
        AssertEquals(1, closeCount[0]);
        writer.Dispose();
        DirectoryReader reader2 = DirectoryReader.Open(dir);
        reader2.ReaderCacheHelper.AddClosedListener(listener);
        closeCount[0] = 0;
        reader2.Dispose();
        AssertEquals(1, closeCount[0]);
        dir.Dispose();
    }

    public virtual void TestOOBDocID()
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        writer.AddDocument(new Document());
        DirectoryReader r = DirectoryReader.Open(writer);
        writer.Dispose();
        r.GetStoredFields().GetDocument(0);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => r.GetStoredFields().GetDocument(1));
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestTryIncRef()
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        writer.AddDocument(new Document());
        writer.Commit();
        DirectoryReader r = DirectoryReader.Open(dir);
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
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        writer.AddDocument(new Document());
        writer.Commit();
        DirectoryReader r = DirectoryReader.Open(dir);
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
                    AssertFalse(toInc.HasDeletions);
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
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(NewStringField("field1", "foobar", Field.Store.Yes));
        doc.Add(NewStringField("field2", "foobaz", Field.Store.Yes));
        writer.AddDocument(doc);
        DirectoryReader r = writer.GetReader();
        writer.Dispose();
        HashSet<string> fieldsToLoad = new HashSet<string>();
        AssertEquals(0, r.GetStoredFields().GetDocument(0, fieldsToLoad).Fields.Count);
        fieldsToLoad.Add("field1");
        Document doc2 = r.GetStoredFields().GetDocument(0, fieldsToLoad);
        AssertEquals(1, doc2.Fields.Count);
        AssertEquals("foobar", doc2["field1"]);
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestIndexExistsOnNonExistentDirectory()
    {
        FileSystemInfo tempDir = CreateTempDir("testIndexExistsOnNonExistentDirectory");
        Directory dir = NewFSDirectory(tempDir);
        AssertFalse(DirectoryReader.IndexExists(dir));
        dir.Dispose();
    }

    public virtual void TestOpenWithInvalidMinCompatVersion()
    {
        using (Directory dir = NewDirectory())
        using (IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig()))
        {
            Document doc = new Document();
            doc.Add(NewStringField("field1", "foobar", Field.Store.Yes));
            doc.Add(NewStringField("field2", "foobaz", Field.Store.Yes));
            writer.AddDocument(doc);
            writer.Commit();
            IndexCommit commit = DirectoryReader.ListCommits(dir)[0];
            ExpectThrows<ArgumentException>(typeof(ArgumentException), () => DirectoryReader.Open(commit, -1, null));
            DirectoryReader.Open(commit, Random().NextInt(Version.Latest.Major + 1), null).Dispose();
        }
    }

    public virtual void TestOpenWithExecutorService()
    {
        Directory dir = NewDirectory();
        CreateMultiSegmentIndex(dir, 5);
        ExecutorService executor = Executors.NewFixedThreadPool(1, new NamedThreadFactory("TestDirectoryReader"));
        try
        {
            DirectoryReader reader = DirectoryReader.Open(dir, executor);
            AssertNotNull(reader);
            AssertTrue(reader.NumDocs > 0);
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
        Directory dir = NewDirectory();
        CreateMultiSegmentIndex(dir, 3);
        ExecutorService executor = Executors.NewFixedThreadPool(1, new NamedThreadFactory("TestDirectoryReader"));
        IComparer<LeafReader> sorter = WrapperUtils.Create<LeafReader>((r1, r2) => r1.NumDocs.CompareTo(r2.NumDocs));
        try
        {
            DirectoryReader reader = DirectoryReader.Open(dir, sorter, executor);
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
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig());
        Document doc = new Document();
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        writer.AddDocument(doc);
        writer.Commit();
        writer.Dispose();
        IndexCommit commit = DirectoryReader.ListCommits(dir)[0];
        ExecutorService executor = Executors.NewFixedThreadPool(1, new NamedThreadFactory("TestDirectoryReader"));
        try
        {
            DirectoryReader reader = DirectoryReader.Open(commit, executor);
            AssertNotNull(reader);
            AssertEquals(1, reader.NumDocs);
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
        Directory dir = NewDirectory();
        CreateMultiSegmentIndex(dir, 3);
        ExecutorService executor = Executors.NewFixedThreadPool(1, new NamedThreadFactory("TestDirectoryReader"));
        IComparer<LeafReader> sorter = WrapperUtils.Create<LeafReader>((r1, r2) => r1.NumDocs.CompareTo(r2.NumDocs));
        try
        {
            using (DirectoryReader baseReader = DirectoryReader.Open(dir))
            {
                IndexCommit commit = baseReader.IndexCommit;
                DirectoryReader reader = DirectoryReader.Open(commit, Version.MinSupportedMajor, sorter, executor);
                AssertNotNull(reader);
                AssertEquals(baseReader.NumDocs, reader.NumDocs);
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
        Directory dir = NewDirectory();
        CreateMultiSegmentIndex(dir, 3);
        // Should work fine with null executor (fallback to sequential)
        DirectoryReader reader = DirectoryReader.Open(dir, (ExecutorService)null);
        AssertNotNull(reader);
        AssertTrue(reader.NumDocs > 0);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestExecutorServiceExceptionHandling()
    {
        Directory dir = NewDirectory();
        CreateMultiSegmentIndex(dir, 3);
        // Test with shutdown executor
        ExecutorService executor = Executors.NewFixedThreadPool(1, new NamedThreadFactory("TestDirectoryReader"));
        executor.Shutdown();
        ExpectThrows(typeof(Exception), () =>
        {
            DirectoryReader.Open(dir, executor);
        });
        dir.Dispose();
    }

    public virtual void TestExecutorServicePartialFailure()
    {
        Directory dir = NewDirectory();
        CreateMultiSegmentIndex(dir, 3);
        // Create an executor that fails on the second task but succeeds on others
        ExecutorService executor = CreateExecutorServiceThatFailsOneTask();
        try
        {
            ExpectThrows(typeof(Exception), () =>
            {
                DirectoryReader.Open(dir, executor);
            });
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
        public override IFuture<T> Submit<T>(Func<T> task)
        {
            taskCount++;
            if (taskCount == 2)
            {
                // Second task fails
                CompletableFuture<T> future = new CompletableFuture<T>();
                future.CompleteExceptionally(new Exception(new IOException("Simulated failure on segment").Message, new IOException("Simulated failure on segment")));
                return future;
            }
            else
            {
                // Other tasks succeed normally
                return @delegate.Submit(task);
            }
        }

        public override void Shutdown()
        {
            @delegate.Shutdown();
        }

        public override IList<Action> ShutdownNow()
        {
            return @delegate.ShutdownNow();
        }

        public override void Dispose()
        {
            @delegate.Dispose();
        }

        public override bool AwaitTermination(long timeout, TimeUnit unit)
        {
            return @delegate.AwaitTermination(timeout, unit);
        }

        public override void Execute(Action command)
        {
            @delegate.Execute(command);
        }
    }

    private void CreateMultiSegmentIndex(Directory dir, int numSegments)
    {
        IndexWriterConfig iwc = NewIndexWriterConfig(NoMergePolicy.Instance);
        iwc.MaxBufferedDocs = 2;
        IndexWriter writer = new IndexWriter(dir, iwc);
        for (int i = 0; i < numSegments; i++)
        {
            Document doc = new Document();
            doc.Add(NewStringField("id", Convert.ToString(i), Field.Store.Yes));
            doc.Add(NewTextField("content", "segment " + i + " content", Field.Store.Yes));
            writer.AddDocument(doc);
            // Force new segment
            writer.Commit();
        }

        writer.Dispose();
    }
}
