using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs.BlockTerms;

/// <summary>
/// <see cref="BlockTermsReader"/> interacts with an instance of this class to manage its terms index. The
/// writer must accept indexed terms (many pairs of BytesRef text + long fileOffset), and then this
/// reader must be able to retrieve the nearest index term to a provided term text.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class TermsIndexReaderBase : IDisposable
{
    public abstract FieldIndexEnum GetFieldEnum(FieldInfo fieldInfo);
    public abstract void Dispose();
    public abstract bool SupportsOrd { get; }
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
        public abstract BytesRef Term { get; }
        /// <summary>
        /// Only implemented if <see cref="TermsIndexReaderBase.SupportsOrd"/> returns true.
        /// </summary>
        public abstract long Seek(long ord);
        /// <summary>
        /// Only implemented if <see cref="TermsIndexReaderBase.SupportsOrd"/> returns true.
        /// </summary>
        public abstract long Ord { get; }
    }
}
