namespace System;
public abstract class FileVisitor<T1>
{
    public abstract FileVisitResult PreVisitDirectory(System.IO.DirectoryInfo dir, BasicFileAttributes attrs);

    public abstract FileVisitResult PostVisitDirectory(System.IO.DirectoryInfo dir, System.IO.IOException impossible);

    public abstract FileVisitResult VisitFile(System.IO.DirectoryInfo file, BasicFileAttributes attrs);

    public abstract FileVisitResult VisitFileFailed(System.IO.DirectoryInfo file, System.IO.IOException exc);
}