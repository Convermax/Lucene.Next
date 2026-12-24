namespace Lucene.Support;

public class DetectThreadLeaks : Attribute
{
    public enum Scope
    {
        SUITE,
        TEST
    }

    public DetectThreadLeaks(Scope scope = Scope.SUITE)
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
