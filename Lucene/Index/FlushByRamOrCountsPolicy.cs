namespace Lucene.Index;

/// <summary>
/// <para>
/// Default <see cref="FlushPolicy"/> implementation that flushes new segments based on RAM used and
/// document count depending on the IndexWriter's <see cref="IndexWriterConfig"/>. It also applies pending
/// deletes based on the number of buffered delete terms.
/// </para>
/// <para>
/// All <see cref="IndexWriterConfig"/> settings are used to mark <see cref="DocumentsWriterPerThread"/> as
/// flush pending during indexing with respect to their live updates.
/// </para>
/// <para>
/// If <see cref="IndexWriterConfig.SetRAMBufferSizeMB(double)"/> is enabled, the largest ram consuming
/// <see cref="DocumentsWriterPerThread"/> will be marked as pending iff the global active RAM consumption
/// is <c>&gt;=</c> the configured max RAM buffer.
/// </para>
/// </summary>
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
            long limit = (long)(indexWriterConfig.GetRAMBufferSizeMB() * 1024.0D * 1024.0D);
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
    /// Marks the most ram consuming active <see cref="DocumentsWriterPerThread"/> flush pending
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
    /// Returns <c>true</c> if this <see cref="FlushPolicy"/> flushes on <see cref="IndexWriterConfig.GetMaxBufferedDocs()"/>, otherwise <c>false</c>.
    /// </summary>
    protected internal virtual bool FlushOnDocCount()
    {
        return indexWriterConfig.GetMaxBufferedDocs() != IndexWriterConfig.DISABLE_AUTO_FLUSH;
    }

    /// <summary>
    /// Returns <c>true</c> if this <see cref="FlushPolicy"/> flushes on <see cref="IndexWriterConfig.GetRAMBufferSizeMB()"/>, otherwise <c>false</c>.
    /// </summary>
    protected internal virtual bool FlushOnRAM()
    {
        return indexWriterConfig.GetRAMBufferSizeMB() != IndexWriterConfig.DISABLE_AUTO_FLUSH;
    }
}
