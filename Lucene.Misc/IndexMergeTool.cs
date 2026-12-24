using System.Globalization;
using Lucene.Index;
using Lucene.Misc.Store;
using Lucene.Store;
using Lucene.Util;
using static Lucene.Index.IndexWriterConfig;

namespace Lucene.Misc;

/// <summary>
/// Merges indices specified on the command line into the index specified as the first command line
/// argument.
/// </summary>
[SuppressForbidden(reason: "System.out required: command line tool")]
public class IndexMergeTool
{
    internal static readonly string USAGE = "Usage: IndexMergeTool [OPTION...] <mergedIndex> <index1> <index2> [index3] ...\n" + "Merges source indexes 'index1' .. 'indexN' into 'mergedIndex'\n" + "\n" + "OPTIONS:\n" + " -merge-policy ClassName  specifies MergePolicy class (must be in CLASSPATH).The default is\n" + "                          'org.apache.lucene.index.TieredMergePolicy.TieredMergePolicy'\n" + " -max-segments N          force-merge's the index to a maximum of N segments. Default is\n" + "                          to execute only the merges according to the merge policy.\n" + " -verbose                 print additional details.\n";
    [SuppressForbidden(reason: "System.err required (verbose mode): command line tool")]
    internal class Options
    {
        internal string mergedIndexPath;
        internal string[] indexPaths;
        internal IndexWriterConfig config = new IndexWriterConfig(null).SetOpenMode(OpenMode.CREATE);
        internal int maxSegments = 0;
        internal static Options Parse(string[] args)
        {
            Options options = new Options();
            int index = 0;
            while (index < args.Length)
            {
                if (!args[index].StartsWith("-", StringComparison.Ordinal))
                {
                    break;
                }

                if (args[index] == "--")
                {
                    break;
                }

                switch (args[index])
                {
                    case "-merge-policy":
                        string clazzName = args[++index];
                        Type clazz = Class.ForName(clazzName).AsSubclass(typeof(MergePolicy));
                        options.config.SetMergePolicy(clazz.GetConstructor().NewInstance<MergePolicy>());
                        break;
                    case "-max-segments":
                        options.maxSegments = int.Parse(args[++index], CultureInfo.InvariantCulture);
                        break;
                    case "-verbose":
                        options.config.SetInfoStream(JavaSystem.Err);
                        break;
                    default:
                        throw new ArgumentException("unrecognized option: '" + args[index] + "'\n" + USAGE);
                }

                index++;
            }

            // process any remaining arguments as the target and source index paths.
            int numPaths = args.Length - index;
            if (numPaths < 3)
            {
                throw new ArgumentException("not enough parameters.\n" + USAGE);
            }

            options.mergedIndexPath = args[index];
            options.indexPaths = new string[numPaths - 1];
            Array.Copy(args, index + 1, options.indexPaths, 0, options.indexPaths.Length);
            return options;
        }
    }

    public static void Main(string[] args)
    {
        Options options = null;
        try
        {
            options = Options.Parse(args);
        }
        catch (ArgumentException e)
        {
            JavaSystem.Err.Println(e.GetMessage());
            JavaSystem.Exit(2);
        }

        // Try to use hardlinks to source segments, if possible.
        Directory mergedIndex = new HardlinkCopyDirectoryWrapper(FSDirectory.Open(new DirectoryInfo(options.mergedIndexPath)));
        Directory[] indexes = new Directory[options.indexPaths.Length];
        for (int i = 0; i < indexes.Length; i++)
        {
            indexes[i] = FSDirectory.Open(new DirectoryInfo(options.indexPaths[i]));
        }

        IndexWriter writer = new IndexWriter(mergedIndex, options.config);
        JavaSystem.Out.Println("Merging...");
        writer.AddIndexes(indexes);
        if (options.maxSegments > 0)
        {
            JavaSystem.Out.Println("Force-merging to " + options.maxSegments + "...");
            writer.ForceMerge(options.maxSegments);
        }

        writer.Dispose();
        JavaSystem.Out.Println("Done.");
    }
}
