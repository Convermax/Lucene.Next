using System.Text;
using Lucene.Tests.Util;

namespace Lucene.Analysis;
public class TestReusableStringReader : LuceneTestCase
{
    public virtual void Test()
    {
        ReusableStringReader reader = new ReusableStringReader();
        AssertEquals(-1, reader.Read());
        //intentionally changed to 0 to make compatible with .NET
        AssertEquals(0, reader.Read(new char[1]));
        //intentionally changed to 0 to make compatible with .NET
        AssertEquals(0, reader.Read(new char[2], 1, 1));
        //AssertEquals(-1, reader.Read(CharBuffer.Wrap(new char[2])));
        reader.SetValue("foobar");
        char[] buf = new char[4];
        AssertEquals(4, reader.Read(buf));
        AssertEquals("foob", new string (buf));
        AssertEquals(2, reader.Read(buf));
        AssertEquals("ar", new string (buf, 0, 2));
        //intentionally changed to 0 to make compatible with .NET
        AssertEquals(0, reader.Read(buf));
        reader.Dispose();
        reader.SetValue("foobar");
        AssertEquals(0, reader.Read(buf, 1, 0));
        AssertEquals(3, reader.Read(buf, 1, 3));
        AssertEquals("foo", new string (buf, 1, 3));
        AssertEquals(2, reader.Read(buf, 2, 2));
        AssertEquals("ba", new string (buf, 2, 2));
        AssertEquals('r', (char)(reader.Read()));
        //intentionally changed to 0 to make compatible with .NET
        AssertEquals(0, reader.Read(buf));
        reader.Dispose();
        reader.SetValue("foobar");
        StringBuilder sb = new StringBuilder();
        int ch;
        while ((ch = reader.Read()) != -1)
        {
            sb.Append((char)(ch));
        }

        reader.Dispose();
        AssertEquals("foobar", sb.ToString());
    }
}