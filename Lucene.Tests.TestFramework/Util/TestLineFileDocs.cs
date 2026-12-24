using J2N;

namespace Lucene.Tests.Util;

public class TestLineFileDocs : LuceneTestCase
{
    /// <summary>
    /// Tests that {@link #expectThrows} behaves correctly when the Runnable throws (an instance of a
    /// subclass of) the expected Exception type: by returning that Exception.
    /// </summary>
    public virtual void TestDateFieldNormalization()
    {
        // europarl corpus uses this data format.
        AssertEquals(LocalDateTime.Of(2023, 2, 23, 0, 0), LineFileDocs.DATE_FIELD_VALUE_TO_LOCALDATETIME.Apply("2023-02-23"));
        // enwiki uses this data format.
        AssertEquals(LocalDateTime.Of(2010, 1, 12, 12, 32, 45), LineFileDocs.DATE_FIELD_VALUE_TO_LOCALDATETIME.Apply("12-JAN-2010 12:32:45.000"));
    }
}
