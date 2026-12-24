namespace Lucene.Tests.MockFile;

public class ShuffleFS : FilterFileSystemProvider
{
    internal readonly int seed;
    /// <summary>
    /// Create a new instance, wrapping {@code delegate}.
    /// </summary>
    public ShuffleFS(FileSystem @delegate, int seed) : base("shuffle://", @delegate)
    {
        this.seed = seed;
    }

    public override DirectoryStream<FileSystemInfo> NewDirectoryStream(FileSystemInfo dir, Filter<FileSystemInfo> filter)
    {
        using (DirectoryStream<FileSystemInfo> stream = base.NewDirectoryStream(dir, filter))
        {
            // read complete directory listing
            IList<FileSystemInfo> contents = new List<FileSystemInfo>();
            foreach (FileSystemInfo path in stream)
            {
                contents.Add(path);
            }

            // sort first based only on filename
            Collections.Sort(contents, WrapperUtils.Create<FileSystemInfo>((path1, path2) => string.CompareOrdinal(path1.GetFileName().ToString(), path2.GetFileName().ToString())));
            // sort based on current class seed
            Collections.Shuffle(contents, new Random(seed));
            return new AnonymousDirectoryStream(contents);
        }
    }

    private sealed class AnonymousDirectoryStream : DirectoryStream<FileSystemInfo>
    {
        public override IEnumerator<FileSystemInfo> GetEnumerator()
        {
            return contents.GetEnumerator();
        }

        public override void Dispose()
        {
        }

        private readonly // read complete directory listing
        IList<FileSystemInfo> contents;
        public AnonymousDirectoryStream(// read complete directory listing
        IList<FileSystemInfo> contents)
        {
            this.contents = contents;
        }
    }
}
