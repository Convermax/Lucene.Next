using Lucene.Index;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Misc.Index;

/// <summary>
/// <para>
/// Command-line tool that enables listing segments in an index, copying specific segments to another
/// index, and deleting segments from an index.
/// </para>
/// <para>
/// This tool does file-level copying of segments files. This means it's unable to split apart a
/// single segment into multiple segments. For example if your index is a single segment, this tool
/// won't help. Also, it does basic file-level copying (using simple File{In,Out}putStream) so it
/// will not work with non FSDirectory Directory impls.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class IndexSplitter
{
    public readonly SegmentInfos infos;
    internal FSDirectory fsDir;
    internal FileSystemInfo dir;
    [SuppressForbidden(reason: "System.err required: command line tool")]
    public static void Main(string[] args)
    {
        if (args.Length < 2)
        {
            JavaSystem.Err.Println("Usage: IndexSplitter <srcDir> -l (list the segments and their sizes)");
            JavaSystem.Err.Println("IndexSplitter <srcDir> <destDir> <segments>+");
            JavaSystem.Err.Println("IndexSplitter <srcDir> -d (delete the following segments)");
            return;
        }

        DirectoryInfo srcDir = new DirectoryInfo(args[0]);
        IndexSplitter @is = new IndexSplitter(srcDir);
        if (!Files.Exists(srcDir))
        {
            throw new Exception("srcdir:" + srcDir.ToAbsolutePath() + " doesn't exist");
        }

        if (args[1].Equals("-l"))
        {
            @is.ListSegments();
        }
        else if (args[1].Equals("-d"))
        {
            @is.Remove(ArrayUtil.CopyOfSubArray(args, 2, args.Length));
        }
        else
        {
            DirectoryInfo targetDir = new DirectoryInfo(args[1]);
            @is.Split(targetDir, ArrayUtil.CopyOfSubArray(args, 2, args.Length));
        }
    }

    public IndexSplitter(FileSystemInfo dir)
    {
        this.dir = dir;
        fsDir = FSDirectory.Open(dir);
        infos = SegmentInfos.ReadLatestCommit(fsDir);
    }

    [SuppressForbidden(reason: "System.out required: command line tool")]
    public virtual void ListSegments()
    {
        DecimalFormat formatter = new DecimalFormat("###,###.###", DecimalFormatSymbols.GetInstance(Locale.ROOT));
        for (int x = 0; x < infos.Count(); x++)
        {
            SegmentCommitInfo info = infos.Info(x);
            string sizeStr = formatter.Format(info.SizeInBytes());
            JavaSystem.Out.Println(info.info.name + " " + sizeStr);
        }
    }

    private SegmentCommitInfo GetInfo(string name)
    {
        for (int x = 0; x < infos.Count(); x++)
        {
            if (name.Equals(infos.Info(x).info.name))
                return infos.Info(x);
        }

        return null;
    }

    public virtual void Remove(string[] segs)
    {
        foreach (string n in segs)
        {
            SegmentCommitInfo info = GetInfo(n);
            infos.Remove(info);
        }

        infos.Changed();
        infos.Commit(fsDir);
    }

    public virtual void Split(FileSystemInfo destDir, string[] segs)
    {
        Files.CreateDirectories(destDir);
        FSDirectory destFSDir = FSDirectory.Open(destDir);
        SegmentInfos destInfos = new SegmentInfos(infos.GetIndexCreatedVersionMajor());
        destInfos.counter = infos.counter;
        foreach (string n in segs)
        {
            SegmentCommitInfo infoPerCommit = GetInfo(n);
            SegmentInfo info = infoPerCommit.info;
            // Same info just changing the dir:
            SegmentInfo newInfo = new SegmentInfo(destFSDir, info.GetVersion(), info.GetMinVersion(), info.name, info.MaxDoc(), info.GetUseCompoundFile(), info.GetHasBlocks(), info.GetCodec(), info.GetDiagnostics(), info.GetId(), Collections.EmptyMap<string, string>(), null);
            destInfos.Add(new SegmentCommitInfo(newInfo, infoPerCommit.GetDelCount(), infoPerCommit.GetSoftDelCount(), infoPerCommit.GetDelGen(), infoPerCommit.GetFieldInfosGen(), infoPerCommit.GetDocValuesGen(), infoPerCommit.GetId()));
            // now copy files over
            ICollection<string> files = infoPerCommit.Files();
            foreach (string srcName in files)
            {
                FileSystemInfo srcFile = dir.Resolve(srcName);
                FileSystemInfo destFile = destDir.Resolve(srcName);
                Files.Copy(srcFile, destFile);
            }
        }

        destInfos.Changed();
        destInfos.Commit(destFSDir); // System.out.println("destDir:"+destDir.getAbsolutePath());
    }
}
