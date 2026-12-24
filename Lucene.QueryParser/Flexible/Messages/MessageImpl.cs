using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Queryparser.Flexible.Messages;

public class MessageImpl : Message
{
    private string key;
    private object[] arguments = new object[0];
    public MessageImpl(string key)
    {
        this.key = key;
    }

    public MessageImpl(string key, params object[] args) : this(key)
    {
        this.arguments = args;
    }

    public virtual object[] GetArguments()
    {
        return this.arguments;
    }

    public virtual string GetKey()
    {
        return this.key;
    }

    public virtual string GetLocalizedMessage()
    {
        return GetLocalizedMessage(Locale.GetDefault());
    }

    public virtual string GetLocalizedMessage(Locale locale)
    {
        return NLS.GetLocalizedMessage(GetKey(), locale, GetArguments());
    }

    public override string ToString()
    {
        object[] args = GetArguments();
        StringBuilder sb = new StringBuilder(GetKey());
        if (args != null)
        {
            for (int i = 0; i < args.Length; i++)
            {
                sb.Append(i == 0 ? " " : ", ").Append(args[i]);
            }
        }

        return sb.ToString();
    }
}
