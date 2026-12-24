using System.Reflection;

namespace J2N;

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
