using System.Reflection;

namespace Lucene.Support;

public class StackFrame
{
    private readonly MethodBase method;

    internal StackFrame(MethodBase method)
    {
        this.method = method;
    }

    public string GetClassName()
    {
        return method.DeclaringType!.GetName();
    }

    public string GetMethodName()
    {
        return method.Name;
    }
}
