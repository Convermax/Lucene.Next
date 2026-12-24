namespace Lucene.Support;

public class FileSystemException : IOException
{
    private readonly string? file;
    private readonly string? other;
    private readonly string? reason;

    public FileSystemException(string? file, string? other, string? reason, Exception? cause = null)
        : base(FormatMessage(file, other, reason), cause)
    {
        this.file = file;
        this.other = other;
        this.reason = reason;
    }

    private static string FormatMessage(string? file, string? other, string? reason)
    {
        string result = file ?? "";
        if (other is not null)
            result += (result.Length > 0 ? " -> " : "") + other;
        if (reason is not null)
            result += (result.Length > 0 ? ": " : "") + reason;
        return result;
    }
}
