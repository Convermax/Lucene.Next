using Lucene.Index;
using Lucene.Store;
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

namespace Lucene.Misc;
public class HighFreqTerms
{
    // The top numTerms will be displayed
    public static readonly int DEFAULT_NUMTERMS = 100;
    [SuppressForbidden(reason: "System.out required: command line tool")]
    public static void Main(string[] args)
    {
        string field = null;
        int numTerms = DEFAULT_NUMTERMS;
        if (args.Length == 0 || args.Length > 4)
        {
            Usage();
            System.Exit(1);
        }

        Lucene.Store.Directory dir = FSDirectory.Open(Paths[args[0]]);
        IComparer<TermStats> comparator = new DocFreqComparator();
        for (int i = 1; i < args.Length; i++)
        {
            if (args[i].Equals("-t"))
            {
                comparator = new TotalTermFreqComparator();
            }
            else
            {
                try
                {
                    numTerms = int.Parse(args[i]);
                }
                catch (NumberFormatException e)
                {
                    field = args[i];
                }
            }
        }

        IndexReader reader = DirectoryReader.Open(dir);
        TermStats[] terms = GetHighFreqTerms(reader, numTerms, field, comparator);
        for (int i = 0; i < terms.Length; i++)
        {
            System.@out.Printf(Locale.ROOT, "%s:%s \t totalTF = %,d \t docFreq = %,d \n", terms[i].field, terms[i].termtext.Utf8ToString(), terms[i].totalTermFreq, terms[i].docFreq);
        }

        reader.Dispose();
    }

    [SuppressForbidden(reason: "System.out required: command line tool")]
    private static void Usage()
    {
        System.@out.Println("\n\n" + "java org.apache.lucene.misc.HighFreqTerms <index dir> [-t] [number_terms] [field]\n\t -t: order by totalTermFreq\n\n");
    }

    /// <summary>
    /// Returns TermStats[] ordered by the specified comparator
    /// </summary>
    public static TermStats[] GetHighFreqTerms(IndexReader reader, int numTerms, string field, IComparer<TermStats> comparator)
    {
        TermStatsQueue tiq = null;
        if (field != null)
        {
            Terms terms = MultiTerms.GetTerms(reader, field);
            if (terms == null)
            {
                throw new Exception("field " + field + " not found");
            }

            Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
            tiq = new TermStatsQueue(numTerms, comparator);
            tiq.Fill(field, termsEnum);
        }
        else
        {
            Collection<string> fields = FieldInfos.GetIndexedFields(reader);
            if (fields.Count == 0)
            {
                throw new Exception("no fields found for this index");
            }

            tiq = new TermStatsQueue(numTerms, comparator);
            foreach (string fieldName in fields)
            {
                Terms terms = MultiTerms.GetTerms(reader, fieldName);
                if (terms != null)
                {
                    tiq.Fill(fieldName, terms.GetEnumerator());
                }
            }
        }

        TermStats[] result = new TermStats[tiq.Count()];
        // we want highest first so we read the queue and populate the array
        // starting at the end and work backwards
        int count = tiq.Count() - 1;
        while (tiq.Count() != 0)
        {
            result[count] = tiq.Pop();
            count--;
        }

        return result;
    }

    /// <summary>
    /// Compares terms by docTermFreq
    /// </summary>
    public sealed class DocFreqComparator : IComparer<TermStats>
    {
        public int Compare(TermStats a, TermStats b)
        {
            int res = Long.Compare(a.docFreq, b.docFreq);
            if (res == 0)
            {
                res = a.field.CompareTo(b.field);
                if (res == 0)
                {
                    res = a.termtext.CompareTo(b.termtext);
                }
            }

            return res;
        }
    }

    /// <summary>
    /// Compares terms by totalTermFreq
    /// </summary>
    public sealed class TotalTermFreqComparator : IComparer<TermStats>
    {
        public int Compare(TermStats a, TermStats b)
        {
            int res = Long.Compare(a.totalTermFreq, b.totalTermFreq);
            if (res == 0)
            {
                res = a.field.CompareTo(b.field);
                if (res == 0)
                {
                    res = a.termtext.CompareTo(b.termtext);
                }
            }

            return res;
        }
    }

    /// <summary>
    /// Priority queue for TermStats objects
    /// </summary>
    internal sealed class TermStatsQueue : PriorityQueue<TermStats>
    {
        internal readonly IComparer<TermStats> comparator;
        internal TermStatsQueue(int size, IComparer<TermStats> comparator) : base(size)
        {
            this.comparator = comparator;
        }

        protected override bool LessThan(TermStats termInfoA, TermStats termInfoB)
        {
            return comparator.Compare(termInfoA, termInfoB) < 0;
        }

        protected void Fill(string field, Lucene.Index.TermsEnum termsEnum)
        {
            BytesRef term = null;
            while ((term = termsEnum.Next()) != null)
            {
                InsertWithOverflow(new TermStats(field, term, termsEnum.DocFreq(), termsEnum.TotalTermFreq()));
            }
        }
    }
}
