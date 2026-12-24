namespace Lucene.Store;

public sealed class TrackingDirectoryWrapper : FilterDirectory
{
    private readonly ICollection<string> createdFileNames = Collections.SynchronizedSet(new HashSet<string>());
    public TrackingDirectoryWrapper(Lucene.Store.Directory @in) : base(@in)
    {
    }

    public override void DeleteFile(string name)
    {
        @in.DeleteFile(name);
        createdFileNames.Remove(name);
    }

    public override Lucene.Store.IndexOutput CreateOutput(string name, Lucene.Store.IOContext context)
    {
        Lucene.Store.IndexOutput output = @in.CreateOutput(name, context);
        createdFileNames.Add(name);
        return output;
    }

    public override Lucene.Store.IndexOutput CreateTempOutput(string prefix, string suffix, Lucene.Store.IOContext context)
    {
        Lucene.Store.IndexOutput tempOutput = @in.CreateTempOutput(prefix, suffix, context);
        createdFileNames.Add(tempOutput.GetName());
        return tempOutput;
    }

    public override void CopyFrom(Lucene.Store.Directory from, string src, string dest, Lucene.Store.IOContext context)
    {
        @in.CopyFrom(from, src, dest, context);
        createdFileNames.Add(dest);
    }

    public override void Rename(string source, string dest)
    {
        @in.Rename(source, dest);
        lock (createdFileNames)
        {
            createdFileNames.Add(dest);
            createdFileNames.Remove(source);
        }
    }

    /// <summary>
    /// NOTE: returns a copy of the created files.
    /// </summary>
    public HashSet<string> GetCreatedFiles()
    {
        return new HashSet<string>(createdFileNames);
    }

    public void ClearCreatedFiles()
    {
        createdFileNames.Clear();
    }
}
