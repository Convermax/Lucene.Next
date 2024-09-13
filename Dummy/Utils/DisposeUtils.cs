using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class WrapperUtils
{
    public static IDisposable Create(Action action)
    {
        return new DispClass(action);
    }
    public static IComparer<T> Create<T>(Func<T,T, int> func)
    {
        return new CompClass<T>(func);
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
}
