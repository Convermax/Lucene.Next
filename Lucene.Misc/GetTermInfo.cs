using Lucene.Index;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Misc;

/// <summary>
/// Utility to get document frequency and total number of occurrences (sum of the tf for each doc) of
/// a term.
/// </summary>
[SuppressForbidden(reason: "System.out required: command line tool")]
public class GetTermInfo
{
    public static void Main(string[] args)
    {
        FSDirectory dir = null;
        string inputStr = null;
        string field = null;
        if (args.Length == 3)
        {
            dir = FSDirectory.Open(new DirectoryInfo(args[0]));
            field = args[1];
            inputStr = args[2];
        }
        else
        {
            Usage();
            JavaSystem.Exit(1);
        }

        DoGetTermInfo(dir, new Term(field, inputStr));
    }

    public static void DoGetTermInfo(Directory dir, Term term)
    {
        IndexReader reader = DirectoryReader.Open(dir);
        JavaSystem.Out.Printf(Locale.Root, "%s:%s \t totalTF = %,d \t doc freq = %,d \n", term.Field, term.Text, reader.GetTotalTermFreq(term), reader.GetDocFreq(term));
    }

    private static void Usage()
    {
        JavaSystem.Out.Println("\n\nusage:\n\t" + "java " + typeof(GetTermInfo).GetName() + " <index dir> field term \n\n");
    }
}
