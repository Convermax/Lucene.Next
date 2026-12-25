using Lucene.Tests.Store;

namespace Lucene.Tests.Util;

internal sealed class AssertDirectoryClosed : IDisposable
{
    internal static readonly string MSG_PREFIX = "Directory not closed: ";
    private readonly BaseDirectoryWrapper dir;
    private readonly ISuiteFailureState failureMarker;
    internal AssertDirectoryClosed(BaseDirectoryWrapper dir, ISuiteFailureState failureMarker)
    {
        this.dir = dir;
        this.failureMarker = failureMarker;
    }

    public void Dispose()
    {
        // We only attempt to check open/closed state if there were no other test
        // failures.
        try
        {
            if (failureMarker.WasSuccessful() && dir.IsOpen())
            {
                JUnitAssert.Fail(MSG_PREFIX + dir);
            }
        }
        finally
        {
            try
            {
                dir.Dispose();
            }
            catch (Exception)
            {
            }
        }
    }
}
