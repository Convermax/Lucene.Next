using Lucene.Store;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// <para>
/// This is an easy-to-use tool that upgrades all segments of an index from previous Lucene versions
/// to the current segment file format. It can be used from command line:
/// </para>
/// <code>
///  java -cp lucene-core.jar org.apache.lucene.index.IndexUpgrader [-delete-prior-commits] [-verbose] indexDir
/// </code>
/// <para>
/// Alternatively this class can be instantiated and <c>Upgrade</c> invoked. It uses <see cref="UpgradeIndexMergePolicy"/> and triggers the upgrade via an forceMerge request to <see cref="IndexWriter"/>.
/// </para>
/// <para>
/// This tool keeps only the last commit in an index; for this reason, if the incoming index has
/// more than one commit, the tool refuses to run by default. Specify <c>-delete-prior-commits</c>
/// to override this, allowing the tool to delete all but the last commit. From Java code this can be
/// enabled by passing <c>true</c> to <c>IndexUpgrader(Directory, InfoStream, bool)</c>.
/// </para>
/// <para>
/// <b>Warning:</b> This tool may reorder documents if the index was partially upgraded before
/// execution (e.g., documents were added). If your application relies on &quot;monotonicity&quot; of
/// doc IDs (which means that the order in which the documents were added to the index is preserved),
/// do a full forceMerge instead. The <see cref="MergePolicy"/> set by <see cref="IndexWriterConfig"/> may also
/// reorder documents.
/// </para>
/// </summary>
public sealed class IndexUpgrader
{
    private static readonly string LOG_PREFIX = "IndexUpgrader";
    [SuppressForbidden(reason: "System.out required: command line tool")]
    private static void PrintUsage()
    {
        JavaSystem.Err.Println("Upgrades an index so all segments created with a previous Lucene version are rewritten.");
        JavaSystem.Err.Println("Usage:");
        JavaSystem.Err.Println("  java " + typeof(IndexUpgrader).GetName() + " [-delete-prior-commits] [-verbose] [-dir-impl X] indexDir");
        JavaSystem.Err.Println("This tool keeps only the last commit in an index; for this");
        JavaSystem.Err.Println("reason, if the incoming index has more than one commit, the tool");
        JavaSystem.Err.Println("refuses to run by default. Specify -delete-prior-commits to override");
        JavaSystem.Err.Println("this, allowing the tool to delete all but the last commit.");
        JavaSystem.Err.Println("Specify a " + typeof(FSDirectory).GetSimpleName() + " implementation through the -dir-impl option to force its use. If no package is specified the " + typeof(FSDirectory).Namespace + " package will be used.");
        JavaSystem.Err.Println("WARNING: This tool may reorder document IDs!");
        JavaSystem.Exit(1);
    }

    // Main method to run {code IndexUpgrader} from the command-line.
    //public static void DoMain(string[] args)
    //{
    //    ParseArgs(args).Upgrade();
    //}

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
                @out = new PrintStreamInfoStream(JavaSystem.Out);
            }
            else if ("-dir-impl".Equals(arg))
            {
                if (i == args.Length - 1)
                {
                    JavaSystem.Out.Println("ERROR: missing value for -dir-impl option");
                    JavaSystem.Exit(1);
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

        FileSystemInfo p = new DirectoryInfo(path);
        Directory dir = null;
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

    private readonly Directory dir;
    private readonly IndexWriterConfig iwc;
    private readonly bool deletePriorCommits;
    /// <summary>
    /// Creates index upgrader on the given directory, using an <see cref="IndexWriter"/> using the given
    /// <c>matchVersion</c>. The tool refuses to upgrade indexes with multiple commit points.
    /// </summary>
    public IndexUpgrader(Directory dir) : this(dir, new IndexWriterConfig(null), false)
    {
    }

    /// <summary>
    /// Creates index upgrader on the given directory, using an <see cref="IndexWriter"/> using the given
    /// <c>matchVersion</c>. You have the possibility to upgrade indexes with multiple commit points
    /// by removing all older ones. If <c>infoStream</c> is not <c>null</c>, all logging output will
    /// be sent to this stream.
    /// </summary>
    public IndexUpgrader(Directory dir, InfoStream infoStream, bool deletePriorCommits) : this(dir, new IndexWriterConfig(null), deletePriorCommits)
    {
        if (null != infoStream)
        {
            this.iwc.SetInfoStream(infoStream);
        }
    }

    /// <summary>
    /// Creates index upgrader on the given directory, using an <see cref="IndexWriter"/> using the given
    /// config. You have the possibility to upgrade indexes with multiple commit points by removing all
    /// older ones.
    /// </summary>
    public IndexUpgrader(Directory dir, IndexWriterConfig iwc, bool deletePriorCommits)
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
            ICollection<IndexCommit> commits = DirectoryReader.ListCommits(dir);
            if (commits.Count > 1)
            {
                throw new ArgumentException("This tool was invoked to not delete prior commit points, but the following commits were found: " + JavaText.Format(commits));
            }
        }

        iwc.SetMergePolicy(new UpgradeIndexMergePolicy(iwc.GetMergePolicy()));
        iwc.SetIndexDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy());
        using (IndexWriter w = new IndexWriter(dir, iwc))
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
            if (Asserts.Enabled && !w.HasUncommittedChanges())
                throw new InvalidOperationException("w.HasUncommittedChanges()");
            w.Commit();
            if (infoStream.IsEnabled(LOG_PREFIX))
            {
                infoStream.Message(LOG_PREFIX, "Committed upgraded metadata to index.");
            }
        }
    }
}
