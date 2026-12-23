using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace J2N;

public class StackWalker
{
    public enum Option
    {
        RETAIN_CLASS_REFERENCE,
        SHOW_REFLECT_FRAMES,
        SHOW_HIDDEN_FRAMES
    }

    public static StackWalker GetInstance(params Option[] options) => new StackWalker();

    // As in Java, the first frame is the method that called Walk.
    [MethodImpl(MethodImplOptions.NoInlining)]
    public T Walk<T>(Func<Stream<global::J2N.StackFrame>, T> fn)
    {
        var frames = new StackTrace(1, false).GetFrames()
            .Select(frame => frame.GetMethod())
            .Where(method => method?.DeclaringType != null)
            .Select(method => new global::J2N.StackFrame(method!));
        return fn(new Stream<global::J2N.StackFrame>(frames));
    }
}
