using J2N;

namespace Lucene.Tests.Mockfile;

internal class WindowsPath : FilterPath
{
    internal static readonly HashSet<char> RESERVED_CHARACTERS = new HashSet<char>(DummyArrays.AsList('<', '>', ':', '"', '\\', '|', '?', '*'));
    internal static readonly HashSet<string> RESERVED_NAMES = new HashSet<string>(DummyArrays.AsList("CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"));
    internal WindowsPath(System.IO.FileSystemInfo path, FilterFileSystem fileSystem) : base(path, fileSystem)
    {
    }

    public override System.IO.FileSystemInfo Resolve(System.IO.FileSystemInfo other)
    {
        CheckInvalidPath(other);
        return Wrap(@delegate.Resolve(ToDelegate(other)));
    }

    private void CheckInvalidPath(System.IO.FileSystemInfo other)
    {
        string fileName = other.GetFileName().ToString();
        if (RESERVED_NAMES.Contains(fileName))
        {
            throw new InvalidPathException(fileName, "File name: " + fileName + " is one of the reserved file names");
        }

        for (int i = 0; i < fileName.Length; i++)
        {
            if (RESERVED_CHARACTERS.Contains(fileName.CharAt(i)))
            {
                throw new InvalidPathException(fileName, "File name: " + fileName + " contains a reserved character: " + fileName.CharAt(i));
            }
        }
    }
}
