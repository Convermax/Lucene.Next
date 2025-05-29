using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Search;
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

namespace Org.Apache.Lucene.Search;
public class TestLongValuesSource : LuceneTestCase
{
    private static readonly long LEAST_LONG_VALUE = 45L;
    private Org.Apache.Lucene.Store.Directory dir;
    private IndexReader reader;
    private IndexSearcher searcher;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        int numDocs = TestUtil.NextInt(Random(), 2049, 4000);
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
            document.Add(NewTextField("english", English.IntToEnglish(i), Field.Store.NO));
            document.Add(NewTextField("oddeven", (i % 2 == 0) ? "even" : "odd", Field.Store.NO));
            document.Add(new NumericDocValuesField("int", Random().NextInt()));
            document.Add(new NumericDocValuesField("long", Random().NextLong()));
            if (i == 545)
                document.Add(new NumericDocValuesField("onefield", LEAST_LONG_VALUE));
            iw.AddDocument(document);
        }

        reader = iw.GetReader();
        iw.Dispose();
        searcher = NewSearcher(reader);
    }

    public override void TearDown()
    {
        reader.Dispose();
        dir.Dispose();
        base.TearDown();
    }

    public virtual void TestSortMissingZeroDefault()
    {
        LongValuesSource onefield = LongValuesSource.FromLongField("onefield");
        // sort decreasing
        TopDocs results = searcher.Search(new MatchAllDocsQuery(), 1, new Sort(onefield.GetSortField(true)));
        FieldDoc first = (FieldDoc)(results.scoreDocs[0]);
        AssertEquals(LEAST_LONG_VALUE, first.fields[0]);
        // sort increasing
        results = searcher.Search(new MatchAllDocsQuery(), 1, new Sort(onefield.GetSortField(false)));
        first = (FieldDoc)(results.scoreDocs[0]);
        AssertEquals(0L, first.fields[0]);
    }

    public virtual void TestSortMissingExplicit()
    {
        LongValuesSource onefield = LongValuesSource.FromLongField("onefield");
        // sort decreasing, missing last
        SortField oneFieldSort = onefield.GetSortField(true);
        oneFieldSort.SetMissingValue(long.MinValue);
        TopDocs results = searcher.Search(new MatchAllDocsQuery(), 1, new Sort(oneFieldSort));
        FieldDoc first = (FieldDoc)(results.scoreDocs[0]);
        AssertEquals(LEAST_LONG_VALUE, first.fields[0]);
        // sort increasing, missing last
        oneFieldSort = onefield.GetSortField(false);
        oneFieldSort.SetMissingValue(long.MaxValue);
        results = searcher.Search(new MatchAllDocsQuery(), 1, new Sort(oneFieldSort));
        first = (FieldDoc)(results.scoreDocs[0]);
        AssertEquals(LEAST_LONG_VALUE, first.fields[0]);
    }

    public virtual void TestSimpleFieldEquivalences()
    {
        CheckSorts(new MatchAllDocsQuery(), new Sort(new SortField("int", SortField.Type.INT, Random().NextBoolean())));
        CheckSorts(new MatchAllDocsQuery(), new Sort(new SortField("long", SortField.Type.LONG, Random().NextBoolean())));
    }

    public virtual void TestHashCodeAndEquals()
    {
        LongValuesSource vs1 = LongValuesSource.FromLongField("long");
        LongValuesSource vs2 = LongValuesSource.FromLongField("long");
        AssertEquals(vs1, vs2);
        AssertEquals(vs1.GetHashCode(), vs2.GetHashCode());
        LongValuesSource v3 = LongValuesSource.FromLongField("int");
        AssertFalse(vs1.Equals(v3));
    }

    public virtual void TestSimpleFieldSortables()
    {
        int n = AtLeast(4);
        for (int i = 0; i < n; i++)
        {
            Sort sort = RandomSort();
            CheckSorts(new MatchAllDocsQuery(), sort);
            CheckSorts(new TermQuery(new Term("english", "one")), sort);
        }
    }

    public virtual void TestRewriteSame()
    {
        SortField longField = LongValuesSource.Constant(1L).GetSortField(false);
        AssertSame(longField, longField.Rewrite(searcher));
    }

    internal virtual Sort RandomSort()
    {
        bool reversed = Random().NextBoolean();
        SortField[] fields = new SortField[]
        {
            new SortField("int", SortField.Type.INT, reversed),
            new SortField("long", SortField.Type.LONG, reversed)
        };
        Collections.Shuffle(Arrays.AsList(fields), Random());
        int numSorts = TestUtil.NextInt(Random(), 1, fields.Length);
        return new Sort(ArrayUtil.CopyOfSubArray(fields, 0, numSorts));
    }

    // Take a Sort, and replace any field sorts with Sortables
    internal virtual Sort ConvertSortToSortable(Sort sort)
    {
        SortField[] original = sort.GetSort();
        SortField[] mutated = new SortField[original.Length];
        for (int i = 0; i < mutated.Length; i++)
        {
            if (Random().NextInt(3) > 0)
            {
                SortField s = original[i];
                bool reverse = s.GetType() == SortField.Type.SCORE || s.GetReverse();
                switch (s.GetType())
                {
                    case INT:
                        mutated[i] = LongValuesSource.FromIntField(s.GetField()).GetSortField(reverse);
                        break;
                    case LONG:
                        mutated[i] = LongValuesSource.FromLongField(s.GetField()).GetSortField(reverse);
                        break;
                    case CUSTOM:
                    case DOUBLE:
                    case FLOAT:
                    case DOC:
                    case REWRITEABLE:
                    case STRING:
                    case STRING_VAL:
                    case SCORE:
                    default:
                        mutated[i] = original[i];
                        break;
                }
            }
            else
            {
                mutated[i] = original[i];
            }
        }

        return new Sort(mutated);
    }

    internal virtual void CheckSorts(Query query, Sort sort)
    {
        int size = TestUtil.NextInt(Random(), 1, searcher.GetIndexReader().MaxDoc() / 5);
        Sort mutatedSort = ConvertSortToSortable(sort);
        TopDocs actual = searcher.Search(query, size, mutatedSort, Random().NextBoolean());
        TopDocs expected = searcher.Search(query, size, sort, Random().NextBoolean());
        CheckHits.CheckEqual(query, expected.scoreDocs, actual.scoreDocs);
        if (size < actual.totalHits.Value())
        {
            expected = searcher.SearchAfter(expected.scoreDocs[size - 1], query, size, sort);
            actual = searcher.SearchAfter(actual.scoreDocs[size - 1], query, size, mutatedSort);
            CheckHits.CheckEqual(query, expected.scoreDocs, actual.scoreDocs);
        }
    }
}