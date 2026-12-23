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
using System.Globalization;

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
            DummySystem.Exit(1);
        }

        Lucene.Store.Directory dir = FSDirectory.Open(new DirectoryInfo(args[0]));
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
                    numTerms = int.Parse(args[i], CultureInfo.InvariantCulture);
                }
                catch (Exception e) when (e is FormatException or OverflowException)
                {
                    field = args[i];
                }
            }
        }

        IndexReader reader = DirectoryReader.Open(dir);
        TermStats[] terms = GetHighFreqTerms(reader, numTerms, field, comparator);
        for (int i = 0; i < terms.Length; i++)
        {
            DummySystem.@out.Printf(Locale.ROOT, "%s:%s \t totalTF = %,d \t docFreq = %,d \n", terms[i].field, terms[i].termtext.Utf8ToString(), terms[i].totalTermFreq, terms[i].docFreq);
        }

        reader.Dispose();
    }

    [SuppressForbidden(reason: "System.out required: command line tool")]
    private static void Usage()
    {
        DummySystem.@out.Println("\n\n" + "java org.apache.lucene.misc.HighFreqTerms <index dir> [-t] [number_terms] [field]\n\t -t: order by totalTermFreq\n\n");
    }

    /// <summary>
    /// Returns TermStats[] ordered by the specified comparator
    /// </summary>
    public static TermStats[] GetHighFreqTerms(IndexReader reader, int numTerms, string field, IComparer<TermStats> comparator)
    {
        PriorityQueue<TermStats> tiq = null;
        if (field != null)
        {
            Terms terms = MultiTerms.GetTerms(reader, field);
            if (terms == null)
            {
                throw new Exception("field " + field + " not found");
            }

            Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
            tiq = PriorityQueue.UsingComparator(numTerms, comparator);
            Fill(tiq, field, termsEnum);
        }
        else
        {
            ICollection<string> fields = FieldInfos.GetIndexedFields(reader);
            if (fields.Count == 0)
            {
                throw new Exception("no fields found for this index");
            }

            tiq = PriorityQueue.UsingComparator(numTerms, comparator);
            foreach (string fieldName in fields)
            {
                Terms terms = MultiTerms.GetTerms(reader, fieldName);
                if (terms != null)
                {
                    Fill(tiq, fieldName, terms.GetEnumerator());
                }
            }
        }

        return tiq.DrainToArrayHighestFirst(count => new TermStats[count]);
    }

    /// <summary>
    /// Compares terms by {@link TermStats#docFreq}
    /// </summary>
    public sealed class DocFreqComparator : IComparer<TermStats>
    {
        public int Compare(TermStats a, TermStats b)
        {
            int res = a.docFreq.CompareTo(b.docFreq);
            if (res == 0)
            {
                res = string.CompareOrdinal(a.field, b.field);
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
            int res = a.totalTermFreq.CompareTo(b.totalTermFreq);
            if (res == 0)
            {
                res = string.CompareOrdinal(a.field, b.field);
                if (res == 0)
                {
                    res = a.termtext.CompareTo(b.termtext);
                }
            }

            return res;
        }
    }

    private static void Fill(PriorityQueue<TermStats> queue, string field, Lucene.Index.TermsEnum termsEnum)
    {
        BytesRef term = null;
        while ((term = termsEnum.Next()) != null)
        {
            queue.InsertWithOverflow(new TermStats(field, term, termsEnum.DocFreq(), termsEnum.TotalTermFreq()));
        }
    }
}