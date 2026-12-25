using Lucene.Store;
using Lucene.Util;

namespace Lucene.Codecs.UniformSplit;

/// <summary>
/// <para>
/// Immutable stateless index dictionary kept in RAM.
/// </para>
/// <para>
/// Implementations must be immutable.
/// </para>
/// <para>
/// Use <see cref="Lucene.Codecs.UniformSplit.IIndexDictionary.IBuilder"/> to build the <see cref="IIndexDictionary"/>.
/// </para>
/// <para>
/// Create a stateful <c>IndexDictionary.Browser</c> to seek a term in this <see cref="IIndexDictionary"/> and get its corresponding block file pointer to the terms block file.
/// </para>
/// <para>
/// There is a single implementation of this interface, <see cref="FSTDictionary"/>. However this
/// interface allows you to plug easily a new kind of index dictionary to experiment and improve the
/// existing one.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public interface IIndexDictionary
{
    /// <summary>
    /// Writes this dictionary to the provided output.
    /// </summary>
    /// <param name="blockEncoder">The <see cref="BlockEncoder"/> for specific encoding of this index dictionary; or
    ///     null if none.</param>
    void Write(DataOutput output, BlockEncoder blockEncoder);
    /// <summary>
    /// Creates a new <c>IndexDictionary.Browser</c>.
    /// </summary>
    IBrowserInterface GetBrowser();
    /// <summary>
    /// Builds an immutable <see cref="IIndexDictionary"/>.
    /// </summary>
    public interface IBuilder
    {
        /// <summary>
        /// <para>
        /// Adds a [block key - block file pointer] entry to the dictionary.
        /// </para>
        /// <para>
        /// The Uniform Split technique adds block keys in the dictionary. See <see cref="BlockReader"/> and
        /// <see cref="TermBytes"/> for more info about block key and minimal distinguishing prefix (MDP).
        /// </para>
        /// <para>
        /// All block keys are added in strictly increasing order of the block file pointers, this
        /// allows long encoding optimizations such as with <c>lucene.util.fst.PositiveIntOutputs</c> for <c>lucene.util.fst.FST</c>.
        /// </para>
        /// </summary>
        /// <param name="blockKey">The block key which is the minimal distinguishing prefix (MDP) of the first
        ///     term of a block.</param>
        /// <param name="blockFilePointer">Non-negative file pointer to the start of the block in the block
        ///     file.</param>
        void Add(BytesRef blockKey, long blockFilePointer);
        /// <summary>
        /// Builds the immutable <see cref="IIndexDictionary"/> for the added entries.
        /// </summary>
        IIndexDictionary Build();
    }

    /// <summary>
    /// Stateful <c>IndexDictionary.Browser</c> to seek a term in this <see cref="IIndexDictionary"/> and get
    /// its corresponding block file pointer in the block file.
    /// </summary>
    public interface IBrowserInterface
    {
        /// <summary>
        /// Seeks the given term in the <see cref="IIndexDictionary"/> and returns its corresponding block file
        /// pointer.
        /// </summary>
        /// <returns>The block file pointer corresponding to the term if it matches exactly a block key in
        ///     the dictionary. Otherwise the floor block key, which is the greatest block key present in
        ///     the dictionary that is alphabetically preceding the searched term. Otherwise <c>-1</c>
        ///     if there is no floor block key because the searched term precedes alphabetically the
        ///     first block key of the dictionary.</returns>
        long SeekBlock(BytesRef term);
    }

    /// <summary>
    /// <para>
    /// Supplier for a new stateful <c>Browser</c> created on the immutable <see cref="IIndexDictionary"/>.
    /// </para>
    /// <para>
    /// The immutable <see cref="IIndexDictionary"/> is lazy loaded thread safely. This lazy loading allows
    /// us to load it only when <c>lucene.index.TermsEnum.SeekCeil</c> or <c>lucene.index.TermsEnum.SeekExact</c> are called (it is not loaded for a direct
    /// all-terms enumeration).
    /// </para>
    /// </summary>
    public delegate IBrowserInterface BrowserSupplier();
    //public interface BrowserSupplier : IOSupplier<BrowserInterface>
    //{
    //}
}
