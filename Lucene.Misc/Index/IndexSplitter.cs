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

namespace Lucene.Misc.Index;
public class IndexSplitter
{
    public readonly SegmentInfos infos;
    internal FSDirectory fsDir;
    internal System.IO.FileSystemInfo dir;
    [SuppressForbidden(reason: "System.err required: command line tool")]
    public static void Main(string[] args)
    {
        if (args.Length < 2)
        {
            DummySystem.err.Println("Usage: IndexSplitter <srcDir> -l (list the segments and their sizes)");
            DummySystem.err.Println("IndexSplitter <srcDir> <destDir> <segments>+");
            DummySystem.err.Println("IndexSplitter <srcDir> -d (delete the following segments)");
            return;
        }

        System.IO.DirectoryInfo srcDir = new DirectoryInfo(args[0]);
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
            System.IO.DirectoryInfo targetDir = new DirectoryInfo(args[1]);
            @is.Split(targetDir, ArrayUtil.CopyOfSubArray(args, 2, args.Length));
        }
    }

    public IndexSplitter(System.IO.FileSystemInfo dir)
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
            DummySystem.@out.Println(info.info.name + " " + sizeStr);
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

    public virtual void Split(System.IO.FileSystemInfo destDir, string[] segs)
    {
        Files.CreateDirectories(destDir);
        FSDirectory destFSDir = FSDirectory.Open(destDir);
        SegmentInfos destInfos = new SegmentInfos(infos.GetIndexCreatedVersionMajor());
        destInfos.counter = infos.counter;
        foreach (string n in segs)
        {
            SegmentCommitInfo infoPerCommit = GetInfo(n);
            Lucene.Index.SegmentInfo info = infoPerCommit.info;
            // Same info just changing the dir:
            Lucene.Index.SegmentInfo newInfo = new Lucene.Index.SegmentInfo(destFSDir, info.GetVersion(), info.GetMinVersion(), info.name, info.MaxDoc(), info.GetUseCompoundFile(), info.GetHasBlocks(), info.GetCodec(), info.GetDiagnostics(), info.GetId(), Collections.EmptyMap<string, string>(), null);
            destInfos.Add(new SegmentCommitInfo(newInfo, infoPerCommit.GetDelCount(), infoPerCommit.GetSoftDelCount(), infoPerCommit.GetDelGen(), infoPerCommit.GetFieldInfosGen(), infoPerCommit.GetDocValuesGen(), infoPerCommit.GetId()));
            // now copy files over
            ICollection<string> files = infoPerCommit.Files();
            foreach (string srcName in files)
            {
                System.IO.FileSystemInfo srcFile = dir.Resolve(srcName);
                System.IO.FileSystemInfo destFile = destDir.Resolve(srcName);
                Files.Copy(srcFile, destFile);
            }
        }

        destInfos.Changed();
        destInfos.Commit(destFSDir); // System.out.println("destDir:"+destDir.getAbsolutePath());
    }
}
