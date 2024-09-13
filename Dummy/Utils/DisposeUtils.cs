using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class DisposeUtils
{
    public static IDisposable Create(Action action)
    {
        return new DispClass(action);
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
}
