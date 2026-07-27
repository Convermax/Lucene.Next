using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public class WrapperUtils
{
    public static Executor Create(Action<Runnable> action)
    {
        return new ThreadPoolExecutor(action);
    }
    public static IDisposable Create(Action action)
    {
        return new DispClass(action);
    }
    public static IEnumerable<T> Create<T>(Func<IEnumerator<T>> action)
    {
        return new IEnumClass<T>(action);
    }
    public static IComparer<T> Create<T>(Func<T,T, int> func)
    {
        return new CompClass<T>(func);
    }
    public static IComparer<T> Create<T>(Func<T, T, bool> func)
    {
        return new CompClass<T>((l, r) => func(l,r).CompareTo(false));
    }
    public static IComparer<T> Create<T>(Func<T, long> func)
    {
        return new ComparableClass<T>(func);
    }

    private class DispClass : IDisposable
    {
        private Action action;

        public DispClass(Action action)
        {
            this.action = action;
        }

        public void Dispose()
        {
            action();
        }
    }
    internal class CompClass<T> : IComparer<T>
    {
        private Func<T, T, int> func;

        public CompClass(Func<T, T, int> func)
        {
            this.func = func;
        }

        public int Compare(T? x, T? y)
        {
            return func(x, y);
        }
    }
    internal class IEnumClass<T> : IEnumerable<T>
    {
        private Func<IEnumerator<T>> action;

        public IEnumClass(Func<IEnumerator<T>> action)
        {
            this.action = action;
        }

        public IEnumerator<T> GetEnumerator()
        {
            return action();
            //throw new NotImplementedException();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
    internal class ComparableClass<T> : IComparer<T>
    {
        private Func<T, long> func;

        public ComparableClass(Func<T, long> func)
        {
            this.func = func;
        }

        public int Compare(T? x, T? y)
        {
            return func(x).CompareTo(func(y));
        }

    }
}
