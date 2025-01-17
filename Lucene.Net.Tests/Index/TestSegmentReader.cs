using Lucene.Document;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Index;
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
public class TestSegmentReader : LuceneTestCase
{
    private Lucene.Store.Directory dir;
    private Lucene.Document.Document testDoc = new Lucene.Document.Document();
    private SegmentReader reader = null;
    // TODO: Setup the reader w/ multiple documents
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        DocHelper.SetupDoc(testDoc);
        SegmentCommitInfo info = DocHelper.WriteDoc(Random(), dir, testDoc);
        reader = new SegmentReader(info, Util.Version.LATEST.major, IOContext.DEFAULT);
    }

    public override void TearDown()
    {
        reader.Dispose();
        dir.Dispose();
        base.TearDown();
    }

    public virtual void Test()
    {
        AssertTrue(dir != null);
        AssertTrue(reader != null);
        AssertTrue(DocHelper.nameValues.Count > 0);
        AssertTrue(DocHelper.NumFields(testDoc) == DocHelper.all.Count);
    }

    public virtual void TestDocument()
    {
        AssertTrue(reader.NumDocs() == 1);
        AssertTrue(reader.MaxDoc() >= 1);
        Lucene.Document.Document result = reader.StoredFields().Document(0);
        AssertTrue(result != null);
        // There are 2 unstored fields on the document that are not preserved across writing
        AssertTrue(DocHelper.NumFields(result) == DocHelper.NumFields(testDoc) - DocHelper.unstored.Count);
        IList<IndexableField> fields = result.GetFields();
        foreach (IndexableField field in fields)
        {
            AssertTrue(field != null);
            AssertTrue(DocHelper.nameValues.ContainsKey(field.Name()));
        }
    }

    public virtual void TestGetFieldNameVariations()
    {
        ICollection<string> allFieldNames = new HashSet<string>();
        ICollection<string> indexedFieldNames = new HashSet<string>();
        ICollection<string> notIndexedFieldNames = new HashSet<string>();
        ICollection<string> tvFieldNames = new HashSet<string>();
        ICollection<string> noTVFieldNames = new HashSet<string>();
        foreach (FieldInfo fieldInfo in reader.GetFieldInfos())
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
            else if (fieldInfo.GetIndexOptions() != IndexOptions.NONE)
            {
                noTVFieldNames.Add(name);
            }
        }

        AssertTrue(allFieldNames.Count == DocHelper.all.Count);
        foreach (string s in allFieldNames)
        {
            AssertTrue(DocHelper.nameValues.ContainsKey(s) == true || s.IsEmpty());
        }

        AssertTrue(indexedFieldNames.Count == DocHelper.indexed.Count);
        foreach (string s in indexedFieldNames)
        {
            AssertTrue(DocHelper.indexed.ContainsKey(s) == true || s.IsEmpty());
        }

        AssertTrue(notIndexedFieldNames.Count == DocHelper.unindexed.Count);
        // Get all indexed fields that are storing term vectors
        AssertTrue(tvFieldNames.Count == DocHelper.termvector.Count);
        AssertTrue(noTVFieldNames.Count == DocHelper.notermvector.Count);
    }

    public virtual void TestTerms()
    {
        ICollection<string> fields = FieldInfos.GetIndexedFields(reader);
        foreach (string field in fields)
        {
            Terms terms = MultiTerms.GetTerms(reader, field);
            AssertNotNull(terms);
            Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
            while (termsEnum.Next() != null)
            {
                BytesRef term = termsEnum.Term();
                AssertTrue(term != null);
                string fieldValue = (string)(DocHelper.nameValues[field]);
                AssertTrue(fieldValue.IndexOf(term.Utf8ToString()) != -1);
            }
        }

        PostingsEnum termDocs = TestUtil.Docs(Random(), reader, DocHelper.TEXT_FIELD_1_KEY, new BytesRef("field"), null, 0);
        AssertTrue(termDocs.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        termDocs = TestUtil.Docs(Random(), reader, DocHelper.NO_NORMS_KEY, new BytesRef(DocHelper.NO_NORMS_TEXT), null, 0);
        AssertTrue(termDocs.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        PostingsEnum positions = MultiTerms.GetTermPostingsEnum(reader, DocHelper.TEXT_FIELD_1_KEY, new BytesRef("field"));
        // NOTE: prior rev of this test was failing to first
        // call next here:
        AssertTrue(positions.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        AssertTrue(positions.DocID() == 0);
        AssertTrue(positions.NextPosition() >= 0);
    }

    public virtual void TestNorms()
    {
        CheckNorms(reader);
    }

    public static void CheckNorms(LeafReader reader)
    {
        // test omit norms
        for (int i = 0; i < DocHelper.fields.Length; i++)
        {
            IndexableField f = DocHelper.fields[i];
            if (f.FieldType().IndexOptions() != IndexOptions.NONE)
            {
                AssertEquals(reader.GetNormValues(f.Name()) != null, !f.FieldType().OmitNorms());
                AssertEquals(reader.GetNormValues(f.Name()) != null, !DocHelper.noNorms.ContainsKey(f.Name()));
                if (reader.GetNormValues(f.Name()) == null)
                {
                    // test for norms of null
                    NumericDocValues norms = MultiDocValues.GetNormValues(reader, f.Name());
                    AssertNull(norms);
                }
            }
        }
    }

    public virtual void TestTermVectors()
    {
        Terms result = reader.TermVectors()[0].Terms(DocHelper.TEXT_FIELD_2_KEY);
        AssertNotNull(result);
        AssertEquals(3, result.Size());
        Lucene.Index.TermsEnum termsEnum = result.GetEnumerator();
        while (termsEnum.Next() != null)
        {
            string term = termsEnum.Term().Utf8ToString();
            int freq = (int)(termsEnum.TotalTermFreq());
            AssertTrue(DocHelper.FIELD_2_TEXT.IndexOf(term) != -1);
            AssertTrue(freq > 0);
        }

        Fields results = reader.TermVectors()[0];
        AssertTrue(results != null);
        AssertEquals("We do not have 3 term freq vectors", 3, results.Count());
    }

    public virtual void TestOutOfBoundsAccess()
    {
        int numDocs = reader.MaxDoc();
        ExpectThrows<IndexOutOfBoundsException>(typeof(IndexOutOfBoundsException), (() =>
        {
            reader.StoredFields().Document(-1);
        }));
        ExpectThrows<IndexOutOfBoundsException>(typeof(IndexOutOfBoundsException), (() =>
        {
            Fields? dummy = reader.TermVectors()[-1];
        }));
        ExpectThrows<IndexOutOfBoundsException>(typeof(IndexOutOfBoundsException), (() =>
        {
            reader.StoredFields().Document(numDocs);
        }));
        ExpectThrows<IndexOutOfBoundsException>(typeof(IndexOutOfBoundsException), (() =>
        {
            Fields? dummy = reader.TermVectors()[numDocs];
        }));
    }
}