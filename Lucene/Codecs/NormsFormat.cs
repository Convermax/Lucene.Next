using Lucene.Index;

namespace Lucene.Codecs;

/// <summary>
/// Encodes/decodes per-document score normalization values.
/// </summary>
public abstract class NormsFormat
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected NormsFormat()
    {
    }

    /// <summary>
    /// Returns a <see cref="Lucene.Codecs.NormsConsumer"/> to write norms to the index.
    /// </summary>
    public abstract NormsConsumer GetNormsConsumer(SegmentWriteState state);
    /// <summary>
    /// <para>
    /// Returns a <see cref="Lucene.Codecs.NormsProducer"/> to read norms from the index.
    /// </para>
    /// <para>
    /// NOTE: by the time this call returns, it must hold open any files it will need to use; else,
    /// those files may be deleted. Additionally, required files may be deleted during the execution of
    /// this call before there is a chance to open them. Under these circumstances an IOException
    /// should be thrown by the implementation. IOExceptions are expected and will automatically cause
    /// a retry of the segment opening logic with the newly revised segments.
    /// </para>
    /// </summary>
    public abstract NormsProducer GetNormsProducer(SegmentReadState state);
}
