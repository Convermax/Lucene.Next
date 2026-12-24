using J2N;
using Lucene.Tests.Store;

namespace Lucene.Tests.Util;

internal sealed class AssertDirectoryClosed : IDisposable
{
    internal static readonly string MSG_PREFIX = "Directory not closed: ";
    private readonly BaseDirectoryWrapper dir;
    private readonly SuiteFailureState failureMarker;
    internal AssertDirectoryClosed(BaseDirectoryWrapper dir, SuiteFailureState failureMarker)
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
                DummyAssert.Fail(MSG_PREFIX + dir);
            }
        }
        finally
        {
            try
            {
                dir.Dispose();
            }
            catch (Exception _)
            {
            }
        }
    }
}
