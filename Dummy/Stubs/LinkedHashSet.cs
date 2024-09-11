
namespace System;
public class LinkedHashSet<T1>:HashSet<T1>
{
    private HashSet<T1> originalNames;

    public LinkedHashSet(HashSet<T1> originalNames)
    {
        this.originalNames = originalNames;
    }

}