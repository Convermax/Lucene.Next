using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Codecs.Blockterms;
public abstract class TermsIndexWriterBase : IDisposable
{
    /// <summary>
    /// Terms index API for a single field.
    /// </summary>
    public abstract class FieldWriter
    {
        public abstract bool CheckIndexTerm(BytesRef text, TermStats stats);
        public abstract void Add(BytesRef text, TermStats stats, long termsFilePointer);
        public abstract void Finish(long termsFilePointer);
    }

    public abstract FieldWriter AddField(FieldInfo fieldInfo, long termsFilePointer);
    public abstract void Dispose();
}