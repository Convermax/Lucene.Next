using System.Globalization;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Misc;

/// <summary>
/// <para>
/// <c>HighFreqTerms</c> class extracts the top n most frequent terms (by document frequency)
/// from an existing Lucene index and reports their document frequency.
/// </para>
/// <para>
/// If the -t flag is given, both document frequency and total tf (total number of occurrences)
/// are reported, ordered by descending total tf.
/// </para>
/// </summary>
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
            JavaSystem.Exit(1);
        }

        Directory dir = FSDirectory.Open(new DirectoryInfo(args[0]));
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
            JavaSystem.Out.Printf(Locale.ROOT, "%s:%s \t totalTF = %,d \t docFreq = %,d \n", terms[i].field, terms[i].termtext.Utf8ToString(), terms[i].totalTermFreq, terms[i].docFreq);
        }

        reader.Dispose();
    }

    [SuppressForbidden(reason: "System.out required: command line tool")]
    private static void Usage()
    {
        JavaSystem.Out.Println("\n\n" + "java org.apache.lucene.misc.HighFreqTerms <index dir> [-t] [number_terms] [field]\n\t -t: order by totalTermFreq\n\n");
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

            TermsEnum termsEnum = terms.GetEnumerator();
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
    /// Compares terms by <c>TermStats.DocFreq</c>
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

    private static void Fill(PriorityQueue<TermStats> queue, string field, TermsEnum termsEnum)
    {
        BytesRef term = null;
        while ((term = termsEnum.Next()) != null)
        {
            queue.InsertWithOverflow(new TermStats(field, term, termsEnum.DocFreq(), termsEnum.TotalTermFreq()));
        }
    }
}
