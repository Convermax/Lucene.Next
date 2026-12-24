using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs.BlockTerms;

public abstract class TermsIndexReaderBase : IDisposable
{
    public abstract FieldIndexEnum GetFieldEnum(FieldInfo fieldInfo);
    public abstract void Dispose();
    public abstract bool SupportsOrd();
    /// <summary>
    /// Similar to TermsEnum, except, the only "metadata" it reports for a given indexed term is the
    /// long fileOffset into the main terms dictionary file.
    /// </summary>
    public abstract class FieldIndexEnum
    {
        /// <summary>
        /// Seeks to "largest" indexed term that's &lt;= term; returns file pointer index (into the main
        /// terms index file) for that term
        /// </summary>
        public abstract long Seek(BytesRef term);
        /// <summary>
        /// Returns -1 at end
        /// </summary>
        public abstract long Next();
        public abstract BytesRef Term();
        /// <summary>
        /// Only implemented if {@link TermsIndexReaderBase#supportsOrd()} returns true.
        /// </summary>
        public abstract long Seek(long ord);
        /// <summary>
        /// Only implemented if {@link TermsIndexReaderBase#supportsOrd()} returns true.
        /// </summary>
        public abstract long Ord();
    }
}
