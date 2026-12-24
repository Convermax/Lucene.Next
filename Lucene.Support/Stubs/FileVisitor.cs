namespace Lucene.Support;

public abstract class FileVisitor<T1>
{
    public abstract FileVisitResult PreVisitDirectory(System.IO.FileSystemInfo dir, BasicFileAttributes attrs);

    public abstract FileVisitResult PostVisitDirectory(System.IO.FileSystemInfo dir, System.IO.IOException impossible);

    public abstract FileVisitResult VisitFile(System.IO.FileSystemInfo file, BasicFileAttributes attrs);

    public abstract FileVisitResult VisitFileFailed(System.IO.FileSystemInfo file, System.IO.IOException exc);
}
