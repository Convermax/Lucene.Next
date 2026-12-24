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

public class MessagesTestBundle : NLS
{
    private static readonly string BUNDLE_NAME = typeof(MessagesTestBundle).GetName();
    private MessagesTestBundle()
    {
    }

    static MessagesTestBundle()
    {
        // register all string ids with NLS class and initialize static string
        // values
        NLS.InitializeMessages(BUNDLE_NAME, typeof(MessagesTestBundle));
    }

    // static string must match the strings in the property files.
    public static string Q0001E_INVALID_SYNTAX;
    public static string Q0004E_INVALID_SYNTAX_ESCAPE_UNICODE_TRUNCATION;
    // this message is missing from the properties file
    public static string Q0005E_MESSAGE_NOT_IN_BUNDLE;
}
