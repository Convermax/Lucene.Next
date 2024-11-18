namespace System;
public class EnumSet<T1>:HashSet<T1>
{
    public static EnumSet<T1> AllOf(Type type)
    {
        throw new NotImplementedException();
    }

    public static EnumSet<T1> ComplementOf(EnumSet<T1> options)
    {
        throw new NotImplementedException();
    }

    public static EnumSet<T1> Of(params T1[] args)
    {
        throw new Exception();
    }

}