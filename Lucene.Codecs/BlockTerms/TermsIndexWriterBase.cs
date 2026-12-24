using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs.BlockTerms;

/// <summary>
/// Base class for terms index implementations to plug into <see cref="BlockTermsWriter"/>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="TermsIndexReaderBase"/>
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
