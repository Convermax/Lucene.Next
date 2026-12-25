namespace Lucene.Support;

public class DetectThreadLeaks : Attribute
{
    public enum Scope
    {
        Suite,
        Test
    }

    public DetectThreadLeaks(Scope scope = Scope.Suite)
    {
    }

    public class LingerTimeAttribute : Attribute
    {
        public LingerTimeAttribute(int millis)
        {
        }
    }

    public class ExcludeThreadsAttribute : Attribute
    {
        public ExcludeThreadsAttribute(params Type[] types)
        {
        }
    }
}
