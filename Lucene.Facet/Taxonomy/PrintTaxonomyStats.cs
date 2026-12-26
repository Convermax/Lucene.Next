using Lucene.Facet.Taxonomy.Directories;
using Lucene.Store;
using Lucene.Util;
using ChildrenIterator = Lucene.Facet.Taxonomy.TaxonomyReader.ChildrenIterator;

namespace Lucene.Facet.Taxonomy;

/// <summary>
/// Prints how many ords are under each dimension.
/// </summary>

// java -cp ../build/core/classes/java:../build/facet/classes/java
// org.apache.lucene.facet.util.PrintTaxonomyStats -printTree
// /s2/scratch/indices/wikibig.trunk.noparents.facets.Lucene41.nd1M/facets
public class PrintTaxonomyStats
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public PrintTaxonomyStats()
    {
    }

    /// <summary>
    /// Command-line tool.
    /// </summary>
    [SuppressForbidden(reason: "System.out required: command line tool")]
    public static void Main(string[] args)
    {
        bool printTree = false;
        string path = null;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i].Equals("-printTree"))
            {
                printTree = true;
            }
            else
            {
                path = args[i];
            }
        }

        if (args.Length != (printTree ? 2 : 1))
        {
            Console.Out.WriteLine("\nUsage: PrintTaxonomyStats [-printTree] /path/to/taxonomy/index\n");
            Environment.Exit(1);
        }

        Directory dir = FSDirectory.Open(new DirectoryInfo(path));
        TaxonomyReader r = new DirectoryTaxonomyReader(dir);
        PrintStats(r, Console.Out, printTree);
        r.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Recursively prints stats for all ordinals.
    /// </summary>
    public static void PrintStats(TaxonomyReader r, TextWriter @out, bool printTree)
    {
        @out.WriteLine(r.Size + " total categories.");

        ChildrenIterator it = r.GetChildren(TaxonomyReader.RootOrdinal);
        int child;
        while ((child = it.Next()) != TaxonomyReader.InvalidOrdinal)
        {
            ChildrenIterator childrenIt = r.GetChildren(child);
            int numImmediateChildren = 0;
            while (childrenIt.Next() != TaxonomyReader.InvalidOrdinal)
            {
                numImmediateChildren++;
            }

            FacetLabel cp = r.GetPath(child);
            @out.WriteLine("/" + cp.Components[0] + ": " + numImmediateChildren + " immediate children; " + (1 + CountAllChildren(r, child)) + " total categories");
            if (printTree)
            {
                PrintAllChildren(@out, r, child, "  ", 1);
            }
        }
    }

    private static int CountAllChildren(TaxonomyReader r, int ord)
    {
        int count = 0;
        ChildrenIterator it = r.GetChildren(ord);
        int child;
        while ((child = it.Next()) != TaxonomyReader.InvalidOrdinal)
        {
            count += 1 + CountAllChildren(r, child);
        }

        return count;
    }

    private static void PrintAllChildren(TextWriter @out, TaxonomyReader r, int ord, string indent, int depth)
    {
        ChildrenIterator it = r.GetChildren(ord);
        int child;
        while ((child = it.Next()) != TaxonomyReader.InvalidOrdinal)
        {
            @out.WriteLine(indent + "/" + r.GetPath(child).Components[depth]);
            PrintAllChildren(@out, r, child, indent + "  ", depth + 1);
        }
    }
}
