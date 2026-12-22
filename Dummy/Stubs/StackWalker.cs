namespace System;

public class StackWalker
{
    public enum Option
    {
        RETAIN_CLASS_REFERENCE,
        SHOW_REFLECT_FRAMES,
        SHOW_HIDDEN_FRAMES
    }

    public static StackWalker GetInstance(params Option[] options) => new StackWalker();

    public T Walk<T>(Func<Stream<global::J2N.StackFrame>, T> fn) => fn(new Stream<global::J2N.StackFrame>(Array.Empty<global::J2N.StackFrame>()));
}
