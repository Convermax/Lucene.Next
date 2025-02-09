using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class VirtualMethod<T>
{
    private readonly Type type;
    private readonly string name;
    private readonly Type[] args;

    public VirtualMethod(Type type, string name, params Type[] args)
    {
        this.type = type;
        this.name = name;
        this.args = args;
    }

    public bool IsOverriddenAsOf(Type type)
    {
        return type.GetMethod(name, args).DeclaringType != this.type;
    }
}
