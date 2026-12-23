using Lucene.Index;
using static Lucene.Index.IndexWriterConfig;
using Lucene.Misc.Store;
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
[SuppressForbidden(reason: "System.out required: command line tool")]
public class IndexMergeTool
{
    internal static readonly string USAGE = "Usage: IndexMergeTool [OPTION...] <mergedIndex> <index1> <index2> [index3] ...\n" + "Merges source indexes 'index1' .. 'indexN' into 'mergedIndex'\n" + "\n" + "OPTIONS:\n" + " -merge-policy ClassName  specifies MergePolicy class (must be in CLASSPATH).The default is\n" + "                          'org.apache.lucene.index.TieredMergePolicy.TieredMergePolicy'\n" + " -max-segments N          force-merge's the index to a maximum of N segments. Default is\n" + "                          to execute only the merges according to the merge policy.\n" + " -verbose                 print additional details.\n";
    [SuppressForbidden(reason: "System.err required (verbose mode): command line tool")]
    internal class Options
    {
        internal string mergedIndexPath;
        internal string[] indexPaths;
        internal Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig(null).SetOpenMode(OpenMode.CREATE);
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
                        options.config.SetInfoStream(DummySystem.err);
                        break;
                    default:
                        throw new ArgumentException("unrecognized option: '" + args[index] + "'\n" + USAGE);
                        break;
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
            DummySystem.err.Println(e.GetMessage());
            DummySystem.Exit(2);
        }

        // Try to use hardlinks to source segments, if possible.
        Lucene.Store.Directory mergedIndex = new HardlinkCopyDirectoryWrapper(FSDirectory.Open(new DirectoryInfo(options.mergedIndexPath)));
        Lucene.Store.Directory[] indexes = new Lucene.Store.Directory[options.indexPaths.Length];
        for (int i = 0; i < indexes.Length; i++)
        {
            indexes[i] = FSDirectory.Open(new DirectoryInfo(options.indexPaths[i]));
        }

        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(mergedIndex, options.config);
        DummySystem.@out.Println("Merging...");
        writer.AddIndexes(indexes);
        if (options.maxSegments > 0)
        {
            DummySystem.@out.Println("Force-merging to " + options.maxSegments + "...");
            writer.ForceMerge(options.maxSegments);
        }

        writer.Dispose();
        DummySystem.@out.Println("Done.");
    }
}