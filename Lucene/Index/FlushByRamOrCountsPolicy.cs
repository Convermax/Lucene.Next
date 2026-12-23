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
internal class FlushByRamOrCountsPolicy : FlushPolicy
{
    public override void OnChange(DocumentsWriterFlushControl control, DocumentsWriterPerThread perThread)
    {
        // Buffered deletes are addressed with 32-bit offsets, so always apply them when they reach
        // the maximum configured byte size to avoid overflows
        if (control.GetDeleteBytesUsed() >= Volatile.Read(ref control.maxDeleteBytes))
        {
            FlushDeletes(control);
        }

        if (perThread != null && FlushOnDocCount() && perThread.GetNumDocsInRAM() >= indexWriterConfig.GetMaxBufferedDocs())
        {
            // Flush this state by num docs
            control.SetFlushPending(perThread);
        }
        else if (FlushOnRAM())
        {
            // flush by RAM
            long limit = (long)((indexWriterConfig.GetRAMBufferSizeMB() * 1024.0D * 1024.0D));
            long activeRam = control.ActiveBytes();
            long deletesRam = control.GetDeleteBytesUsed();
            if (deletesRam >= limit && activeRam >= limit && perThread != null)
            {
                FlushDeletes(control);
                FlushActiveBytes(control, perThread);
            }
            else if (deletesRam >= limit)
            {
                FlushDeletes(control);
            }
            else if (activeRam + deletesRam >= limit && perThread != null)
            {
                FlushActiveBytes(control, perThread);
            }
        }
    }

    private void FlushDeletes(DocumentsWriterFlushControl control)
    {
        control.SetApplyAllDeletes();
        if (infoStream.IsEnabled("FP"))
        {
            infoStream.Message("FP", "force apply deletes bytesUsed=" + control.GetDeleteBytesUsed() + " vs ramBufferMB=" + indexWriterConfig.GetRAMBufferSizeMB());
        }
    }

    private void FlushActiveBytes(DocumentsWriterFlushControl control, DocumentsWriterPerThread perThread)
    {
        if (infoStream.IsEnabled("FP"))
        {
            infoStream.Message("FP", "trigger flush: activeBytes=" + control.ActiveBytes() + " deleteBytes=" + control.GetDeleteBytesUsed() + " vs ramBufferMB=" + indexWriterConfig.GetRAMBufferSizeMB());
        }

        MarkLargestWriterPending(control, perThread);
    }

    /// <summary>
    /// Marks the most ram consuming active {@link DocumentsWriterPerThread} flush pending
    /// </summary>
    protected virtual void MarkLargestWriterPending(DocumentsWriterFlushControl control, DocumentsWriterPerThread perThread)
    {
        DocumentsWriterPerThread largestNonPendingWriter = FindLargestNonPendingWriter(control, perThread);
        if (largestNonPendingWriter != null)
        {
            control.SetFlushPending(largestNonPendingWriter);
        }
    }

    /// <summary>
    /// Returns <code>true</code> if this {@link FlushPolicy} flushes on {@link
    /// IndexWriterConfig#getMaxBufferedDocs()}, otherwise <code>false</code>.
    /// </summary>
    public virtual bool FlushOnDocCount()
    {
        return indexWriterConfig.GetMaxBufferedDocs() != IndexWriterConfig.DISABLE_AUTO_FLUSH;
    }

    /// <summary>
    /// Returns <code>true</code> if this {@link FlushPolicy} flushes on {@link
    /// IndexWriterConfig#getRAMBufferSizeMB()}, otherwise <code>false</code>.
    /// </summary>
    public virtual bool FlushOnRAM()
    {
        return indexWriterConfig.GetRAMBufferSizeMB() != IndexWriterConfig.DISABLE_AUTO_FLUSH;
    }
}