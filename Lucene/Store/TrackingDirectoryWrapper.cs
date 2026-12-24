namespace Lucene.Store;

/// <summary>
/// A delegating Directory that records which files were written to and deleted.
/// </summary>
public sealed class TrackingDirectoryWrapper : FilterDirectory
{
    private readonly ICollection<string> createdFileNames = Collections.SynchronizedSet(new HashSet<string>());
    public TrackingDirectoryWrapper(Directory @in) : base(@in)
    {
    }

    public override void DeleteFile(string name)
    {
        @in.DeleteFile(name);
        createdFileNames.Remove(name);
    }

    public override IndexOutput CreateOutput(string name, IOContext context)
    {
        IndexOutput output = @in.CreateOutput(name, context);
        createdFileNames.Add(name);
        return output;
    }

    public override IndexOutput CreateTempOutput(string prefix, string suffix, IOContext context)
    {
        IndexOutput tempOutput = @in.CreateTempOutput(prefix, suffix, context);
        createdFileNames.Add(tempOutput.GetName());
        return tempOutput;
    }

    public override void CopyFrom(Directory from, string src, string dest, IOContext context)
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
