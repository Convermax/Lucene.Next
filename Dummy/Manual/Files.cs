using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Metadata.Ecma335;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;

namespace System;

public static class Files
{
    public static void Copy(DirectoryInfo directoryInfo1, DirectoryInfo directoryInfo2)
    {
        throw new NotImplementedException();
    }

    public static void CreateDirectories(DirectoryInfo path)
    {
        path.Create();
    }

    public static void CreateDirectories(object value)
    {
        throw new NotImplementedException();
    }

    public static void CreateDirectory(DirectoryInfo f)
    {
        if (f.Exists)
            throw new System.IO.IOException("Directory already exists " + f.FullName);
        f.Create();
    }

    public static DirectoryInfo CreateFile(DirectoryInfo lockFile)
    {
        File.Create(lockFile.FullName).Dispose();
        return lockFile;
    }

    public static DirectoryInfo CreateTempDirectory(string v)
    {
        return Directory.CreateTempSubdirectory(v);
    }

    public static DirectoryInfo CreateTempFile(DirectoryInfo dir, object value1, object value2)
    {
        throw new NotImplementedException();
    }

    public static void Delete(DirectoryInfo file)
    {
        if (!File.Exists(file.FullName))
        {
            throw new FileNotFoundException(file.FullName);
        }
        File.Delete(file.FullName);
    }

    public static void DeleteIfExists(DirectoryInfo file)
    {
        if (!File.Exists(file.FullName))
            return;
        File.Delete(file.FullName);
    }

    public static bool Exists(DirectoryInfo location)
    {
        return File.Exists(location.FullName) || Directory.Exists(location.FullName);
    }

    public static BasicFileAttributeView GetFileAttributeView(DirectoryInfo existing, Type type)
    {
        throw new NotImplementedException();
    }

    public static bool IsDirectory(DirectoryInfo path)
    {
        return File.GetAttributes(path.FullName).HasFlag(FileAttributes.Directory);
    }

    public static bool IsRegularFile(DirectoryInfo directoryInfo)
    {
        throw new NotImplementedException();
    }

    public static void Move(DirectoryInfo v1, DirectoryInfo v2, object aTOMIC_MOVE)
    {
        File.Move(v1.FullName, v2.FullName);
    }

    public static void Move(DirectoryInfo file, DirectoryInfo target)
    {
        throw new NotImplementedException();
    }

    public static StreamReader NewBufferedReader(DirectoryInfo stopwords, Encoding uTF_8)
    {
        throw new NotImplementedException();
    }

    public static StreamReader NewBufferedReader(DirectoryInfo directoryInfo)
    {
        throw new NotImplementedException();
    }

    public static TextWriter NewBufferedWriter(DirectoryInfo directoryInfo, Encoding uTF_8)
    {
        throw new NotImplementedException();
    }

    public static SeekableByteChannel NewByteChannel(DirectoryInfo file, params OpenOption[] options)
    {
        throw new NotImplementedException();
    }

    public static DirectoryStream<DirectoryInfo> NewDirectoryStream(DirectoryInfo dir)
    {
        var entries = Directory.GetFileSystemEntries(dir.FullName)
            .Select(v => new DirectoryInfo(Path.GetRelativePath(dir.FullName, v)))
            .ToList();
        return new DirectoryStream<DirectoryInfo>(entries);
    }

    public static DirectoryStream<DirectoryInfo> NewDirectoryStream(DirectoryInfo dir, string v)
    {
        throw new NotImplementedException();
    }

    public static FileStream NewInputStream(DirectoryInfo path, params OpenOption[] options)
    {
        if (options.Length == 0)
            return File.Open(path.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

        return File.Open(path.FullName, ToMode(options), ToAccess(options), FileShare.ReadWrite);
    }
    public static FileStream NewOutputStream(DirectoryInfo directoryInfo, params OpenOption[] options)
    {
        try
        {
            if (options.Length == 0)
                return NewOutputStream(directoryInfo);
            return File.Open(directoryInfo.FullName, ToMode(options), ToAccess(options), FileShare.Read);
        } 
        catch(IOException ioe) when (ioe.HResult == unchecked((int)0x80070050))
        {
            throw new FileAlreadyExistsException($"File already exists {directoryInfo.FullName}", ioe)
            {
                HResult = ioe.HResult
            };
        }
    }

    private static FileAccess ToAccess(OpenOption[] options)
    {
        var filtered = options.Where(o => o != OpenOption.CREATE_NEW && o != OpenOption.CREATE);
        var item = filtered.Single();
        switch (item)
        {
            case OpenOption.READ:
                return FileAccess.Read;
            case OpenOption.WRITE:
                return FileAccess.Write;
            default:
                throw new NotImplementedException(Convert.ToString(item));
        }
    }

    private static FileMode ToMode(OpenOption[] options)
    {

        var filtered = options.Where(o => o != OpenOption.READ && o != OpenOption.WRITE).ToArray();
        if (options.Length == 1 && options.Contains(OpenOption.READ))
            return FileMode.Open; 
        if (options.Length == 1 && options.Contains(OpenOption.WRITE))
            return FileMode.Open;
        if (filtered.Length == 0)
            return FileMode.Create;
        switch (filtered.Single())
        {
            case OpenOption.CREATE_NEW:
                return FileMode.CreateNew;
            case OpenOption.CREATE:
                return FileMode.Create;
            default:
                throw new NotImplementedException();
        }
    }

    public static FileStream NewOutputStream(DirectoryInfo path)
    {
        return File.Open(path.FullName, FileMode.Create, FileAccess.Write, FileShare.Read);
    }

    public static byte[] ReadAllBytes(DirectoryInfo output)
    {
        throw new NotImplementedException();
    }

    public static IList<string> ReadAllLines(DirectoryInfo forkArgsPath, Charset uTF_8)
    {
        throw new NotImplementedException();
    }

    public static BasicFileAttributes ReadAttributes(DirectoryInfo realPath, Type type)
    {
        return new BasicFileAttributes(new FileInfo(realPath.FullName));
    }

    public static long Size(DirectoryInfo value)
    {
        return new FileInfo(value.FullName).Length;
    }

    public static void WalkFileTree<T>(DirectoryInfo location, FileVisitor<T> visitor)
    {
        foreach(var dir in Directory.GetDirectories(location.FullName))
        {
            var res = new DirectoryInfo(dir);
            visitor.PreVisitDirectory(res, new BasicFileAttributes(new FileInfo(dir)));
            WalkFileTree<T>(res, visitor);
            visitor.PostVisitDirectory(res, null);
        }
        foreach (var dir in Directory.GetFiles(location.FullName))
        {
            visitor.VisitFile(new DirectoryInfo(dir), new BasicFileAttributes(new FileInfo(dir)));
        }
    }
}
