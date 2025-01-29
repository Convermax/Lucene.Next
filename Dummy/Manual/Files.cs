using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        f.Create();
    }

    public static DirectoryInfo CreateFile(DirectoryInfo lockFile)
    {
        throw new NotImplementedException();
    }

    public static DirectoryInfo CreateTempDirectory(string v)
    {
        throw new NotImplementedException();
    }

    public static DirectoryInfo CreateTempFile(DirectoryInfo dir, object value1, object value2)
    {
        throw new NotImplementedException();
    }

    public static void Delete(DirectoryInfo directoryInfo)
    {
        throw new NotImplementedException();
    }

    public static void DeleteIfExists(DirectoryInfo file)
    {
        throw new NotImplementedException();
    }

    public static bool Exists(DirectoryInfo location)
    {
        throw new NotImplementedException();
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
        throw new NotImplementedException();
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

    public static Writer NewBufferedWriter(DirectoryInfo directoryInfo, Encoding uTF_8)
    {
        throw new NotImplementedException();
    }

    public static SeekableByteChannel NewByteChannel(DirectoryInfo file, params OpenOption[] options)
    {
        throw new NotImplementedException();
    }

    public static DirectoryStream<DirectoryInfo> NewDirectoryStream(DirectoryInfo dir)
    {
        throw new NotImplementedException();
    }

    public static DirectoryStream<DirectoryInfo> NewDirectoryStream(DirectoryInfo dir, string v)
    {
        throw new NotImplementedException();
    }

    public static Stream NewInputStream(DirectoryInfo path)
    {
        return File.OpenRead(path.FullName);
    }

    public static Stream NewOutputStream(DirectoryInfo directoryInfo, params OpenOption[] options)
    {
        throw new NotImplementedException();
    }

    public static Stream NewOutputStream(DirectoryInfo path)
    {
        throw new NotImplementedException();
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
        throw new NotImplementedException();
    }

    public static long Size(DirectoryInfo value)
    {
        throw new NotImplementedException();
    }

    public static void WalkFileTree<T>(DirectoryInfo location, FileVisitor<T> visitor)
    {
        throw new NotImplementedException();
    }
}
