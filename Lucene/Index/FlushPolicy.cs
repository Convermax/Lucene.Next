using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// <para>
/// <see cref="FlushPolicy"/> controls when segments are flushed from a RAM resident internal
/// data-structure to the <see cref="IndexWriter"/>s <see cref="Lucene.Store.Directory"/>.
/// </para>
/// <para>
/// Segments are traditionally flushed by:
/// </para>
/// <list type="bullet">
/// <item><description>RAM consumption - configured via <see cref="IndexWriterConfig.SetRAMBufferSizeMB(double)"/></description></item>
/// <item><description>Number of RAM resident documents - configured via <see cref="IndexWriterConfig.SetMaxBufferedDocs(int)"/></description></item>
/// </list>
/// <para>
/// <see cref="IndexWriter"/> consults the provided <see cref="FlushPolicy"/> to control the flushing process.
/// The policy is informed for each added or updated document as well as for each delete term. Based
/// on the <see cref="FlushPolicy"/>, the information provided via <see cref="DocumentsWriterPerThread"/> and
/// <see cref="DocumentsWriterFlushControl"/>, the <see cref="FlushPolicy"/> decides if a <see cref="DocumentsWriterPerThread"/> needs flushing and mark it as flush-pending via <see cref="DocumentsWriterFlushControl.SetFlushPending"/>, or if deletes need to be applied.
/// </para>
/// </summary>
/// <seealso cref="DocumentsWriterFlushControl"/>
/// <seealso cref="DocumentsWriterPerThread"/>
/// <seealso cref="IndexWriterConfig.SetFlushPolicy(FlushPolicy)"/>
internal abstract class FlushPolicy
{
    protected LiveIndexWriterConfig indexWriterConfig;
    protected InfoStream infoStream;
    /// <summary>
    /// <para>
    /// Called for each delete, insert or update. For pure deletes, the given <see cref="DocumentsWriterPerThread"/> may be <c>null</c>.
    /// </para>
    /// <para>
    /// Note: This method is called synchronized on the given <see cref="DocumentsWriterFlushControl"/>
    /// and it is guaranteed that the calling thread holds the lock on the given <see cref="DocumentsWriterPerThread"/>
    /// </para>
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
    /// <para>
    /// Returns the current most RAM consuming non-pending <see cref="DocumentsWriterPerThread"/> with at
    /// least one indexed document.
    /// </para>
    /// <para>
    /// This method will never return <c>null</c>
    /// </para>
    /// </summary>
    protected virtual DocumentsWriterPerThread FindLargestNonPendingWriter(DocumentsWriterFlushControl control, DocumentsWriterPerThread perThread)
    {
        if (Asserts.Enabled && !(perThread.GetNumDocsInRAM() > 0))
            throw new InvalidOperationException("perThread.GetNumDocsInRAM()>0");
        // the dwpt which needs to be flushed eventually
        DocumentsWriterPerThread maxRamUsingWriter = control.FindLargestNonPendingWriter();
        if (Asserts.Enabled && !AssertMessage("set largest ram consuming thread pending on lower watermark"))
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
