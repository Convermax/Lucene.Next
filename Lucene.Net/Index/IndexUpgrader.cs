using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Index;
public sealed class IndexUpgrader
{
    private static readonly string LOG_PREFIX = "IndexUpgrader";
    [SuppressForbidden(reason: "System.out required: command line tool")]
    private static void PrintUsage()
    {
        System.err.Println("Upgrades an index so all segments created with a previous Lucene version are rewritten.");
        System.err.Println("Usage:");
        System.err.Println("  java " + typeof(IndexUpgrader).GetName() + " [-delete-prior-commits] [-verbose] [-dir-impl X] indexDir");
        System.err.Println("This tool keeps only the last commit in an index; for this");
        System.err.Println("reason, if the incoming index has more than one commit, the tool");
        System.err.Println("refuses to run by default. Specify -delete-prior-commits to override");
        System.err.Println("this, allowing the tool to delete all but the last commit.");
        System.err.Println("Specify a " + typeof(FSDirectory).GetSimpleName() + " implementation through the -dir-impl option to force its use. If no package is specified the " + typeof(FSDirectory).GetPackage().GetName() + " package will be used.");
        System.err.Println("WARNING: This tool may reorder document IDs!");
        System.Exit(1);
    }

    /// <summary>
    /// Main method to run {code IndexUpgrader} from the command-line.
    /// </summary>
    public static void Main(string[] args)
    {
        ParseArgs(args).Upgrade();
    }

    /// <summary>
    /// Parse arguments.
    /// </summary>
    [SuppressForbidden(reason: "System.out required: command line tool")]
    internal static IndexUpgrader ParseArgs(string[] args)
    {
        string path = null;
        bool deletePriorCommits = false;
        InfoStream @out = null;
        string dirImpl = null;
        int i = 0;
        while (i < args.Length)
        {
            string arg = args[i];
            if ("-delete-prior-commits".Equals(arg))
            {
                deletePriorCommits = true;
            }
            else if ("-verbose".Equals(arg))
            {
                @out = new PrintStreamInfoStream(System.@out);
            }
            else if ("-dir-impl".Equals(arg))
            {
                if (i == args.Length - 1)
                {
                    System.@out.Println("ERROR: missing value for -dir-impl option");
                    System.Exit(1);
                }

                i++;
                dirImpl = args[i];
            }
            else if (path == null)
            {
                path = arg;
            }
            else
            {
                PrintUsage();
            }

            i++;
        }

        if (path == null)
        {
            PrintUsage();
        }

        System.IO.DirectoryInfo p = Paths[path];
        Org.Apache.Lucene.Store.Directory dir = null;
        if (dirImpl == null)
        {
            dir = FSDirectory.Open(p);
        }
        else
        {
            dir = CommandLineUtil.NewFSDirectory(dirImpl, p);
        }

        return new IndexUpgrader(dir, @out, deletePriorCommits);
    }

    private readonly Org.Apache.Lucene.Store.Directory dir;
    private readonly Org.Apache.Lucene.Index.IndexWriterConfig iwc;
    private readonly bool deletePriorCommits;
    /// <summary>
    /// Creates index upgrader on the given directory, using an {@link IndexWriter} using the given
    /// {@code matchVersion}. The tool refuses to upgrade indexes with multiple commit points.
    /// </summary>
    public IndexUpgrader(Org.Apache.Lucene.Store.Directory dir) : this(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null), false)
    {
    }

    /// <summary>
    /// Creates index upgrader on the given directory, using an {@link IndexWriter} using the given
    /// {@code matchVersion}. You have the possibility to upgrade indexes with multiple commit points
    /// by removing all older ones. If {@code infoStream} is not {@code null}, all logging output will
    /// be sent to this stream.
    /// </summary>
    public IndexUpgrader(Org.Apache.Lucene.Store.Directory dir, InfoStream infoStream, bool deletePriorCommits) : this(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null), deletePriorCommits)
    {
        if (null != infoStream)
        {
            this.iwc.SetInfoStream(infoStream);
        }
    }

    /// <summary>
    /// Creates index upgrader on the given directory, using an {@link IndexWriter} using the given
    /// config. You have the possibility to upgrade indexes with multiple commit points by removing all
    /// older ones.
    /// </summary>
    public IndexUpgrader(Org.Apache.Lucene.Store.Directory dir, Org.Apache.Lucene.Index.IndexWriterConfig iwc, bool deletePriorCommits)
    {
        this.dir = dir;
        this.iwc = iwc;
        this.deletePriorCommits = deletePriorCommits;
    }

    /// <summary>
    /// Perform the upgrade.
    /// </summary>
    public void Upgrade()
    {
        if (!DirectoryReader.IndexExists(dir))
        {
            throw new IndexNotFoundException(dir.ToString());
        }

        if (!deletePriorCommits)
        {
            Collection<IndexCommit> commits = DirectoryReader.ListCommits(dir);
            if (commits.Count > 1)
            {
                throw new ArgumentException("This tool was invoked to not delete prior commit points, but the following commits were found: " + commits);
            }
        }

        iwc.SetMergePolicy(new UpgradeIndexMergePolicy(iwc.GetMergePolicy()));
        iwc.SetIndexDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy());
        using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc))
        {
            InfoStream infoStream = iwc.GetInfoStream();
            if (infoStream.IsEnabled(LOG_PREFIX))
            {
                infoStream.Message(LOG_PREFIX, "Upgrading all pre-" + Version.LATEST + " segments of index directory '" + dir + "' to version " + Version.LATEST + "...");
            }

            w.ForceMerge(1);
            if (infoStream.IsEnabled(LOG_PREFIX))
            {
                infoStream.Message(LOG_PREFIX, "All segments upgraded to version " + Version.LATEST);
                infoStream.Message(LOG_PREFIX, "Enforcing commit to rewrite all index metadata...");
            }

            w.SetLiveCommitData(w.GetLiveCommitData()); // fake change to enforce a commit (e.g. if index has no segments)
            if (!(w.HasUncommittedChanges()))
                Debug.Fail("w.HasUncommittedChanges()");
            w.Commit();
            if (infoStream.IsEnabled(LOG_PREFIX))
            {
                infoStream.Message(LOG_PREFIX, "Committed upgraded metadata to index.");
            }
        }
    }
}