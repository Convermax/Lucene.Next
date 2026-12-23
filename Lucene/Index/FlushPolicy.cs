using Lucene.Store;
using Lucene.Util;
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

namespace Lucene.Index;
internal abstract class FlushPolicy
{
    protected LiveIndexWriterConfig indexWriterConfig;
    protected InfoStream infoStream;
    /// <summary>
    /// Called for each delete, insert or update. For pure deletes, the given {@link
    /// DocumentsWriterPerThread} may be {@code null}.
    /// 
    /// <p>Note: This method is called synchronized on the given {@link DocumentsWriterFlushControl}
    /// and it is guaranteed that the calling thread holds the lock on the given {@link
    /// DocumentsWriterPerThread}
    /// </summary>
    public abstract void OnChange(DocumentsWriterFlushControl control, DocumentsWriterPerThread perThread);
    /// <summary>
    /// Called by DocumentsWriter to initialize the FlushPolicy
    /// </summary>
    internal virtual void Init(LiveIndexWriterConfig indexWriterConfig)
    {
        lock (this)
        {
            this.indexWriterConfig = indexWriterConfig;
            infoStream = indexWriterConfig.GetInfoStream();
        }
    }

    /// <summary>
    /// Returns the current most RAM consuming non-pending {@link DocumentsWriterPerThread} with at
    /// least one indexed document.
    /// 
    /// <p>This method will never return <code>null</code>
    /// </summary>
    protected virtual DocumentsWriterPerThread FindLargestNonPendingWriter(DocumentsWriterFlushControl control, DocumentsWriterPerThread perThread)
    {
        if (Asserts.Enabled && !(perThread.GetNumDocsInRAM() > 0))
            throw new InvalidOperationException("perThread.GetNumDocsInRAM()>0");
        // the dwpt which needs to be flushed eventually
        DocumentsWriterPerThread maxRamUsingWriter = control.FindLargestNonPendingWriter();
        if (Asserts.Enabled && !(AssertMessage("set largest ram consuming thread pending on lower watermark")))
            throw new InvalidOperationException("AssertMessage(\"set largest ram consuming thread pending on lower watermark\")");
        return maxRamUsingWriter;
    }

    private bool AssertMessage(string s)
    {
        if (infoStream.IsEnabled("FP"))
        {
            infoStream.Message("FP", s);
        }

        return true;
    }
}