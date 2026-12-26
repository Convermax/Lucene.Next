using System.Text;
using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Documents;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Util;
using DirectBytesStartArray = Lucene.Util.BytesRefHash.DirectBytesStartArray;

namespace Lucene.Index.Memory;

/// <summary>
/// <para>
/// High-performance single-document main memory Apache Lucene fulltext search index.
/// </para>
/// <para>
/// <b>Overview</b>
/// </para>
/// <para>
/// This class is a replacement/substitute for RAM-resident <see cref="Directory"/> implementations. It
/// is designed to enable maximum efficiency for on-the-fly matchmaking combining structured and
/// fuzzy fulltext search in realtime streaming applications such as Nux XQuery based XML message
/// queues, publish-subscribe systems for Blogs/newsfeeds, text chat, data acquisition and
/// distribution systems, application level routers, firewalls, classifiers, etc. Rather than
/// targeting fulltext search of infrequent queries over huge persistent data archives (historic
/// search), this class targets fulltext search of huge numbers of queries over comparatively small
/// transient realtime data (prospective search). For example as in
/// </para>
/// <code>
/// float score = search(String text, Query query)
/// </code>
/// <para>
/// Each instance can hold at most one Lucene "document", with a document containing zero or more
/// "fields", each field having a name and a fulltext value. The fulltext value is tokenized (split
/// and transformed) into zero or more index terms (aka words) on <c>addField()</c>, according
/// to the policy implemented by an Analyzer. For example, Lucene analyzers can split on whitespace,
/// normalize to lower case for case insensitivity, ignore common terms with little discriminatory
/// value such as "he", "in", "and" (stop words), reduce the terms to their natural linguistic root
/// form such as "fishing" being reduced to "fish" (stemming), resolve synonyms/inflexions/thesauri
/// (upon indexing and/or querying), etc. For details, see <see href="http://today.java.net/pub/a/today/2003/07/30/LuceneIntro.html">Lucene Analyzer Intro</see>.
/// </para>
/// <para>
/// Arbitrary Lucene queries can be run against this class - see Lucene Query Syntax as well as <see href="http://today.java.net/pub/a/today/2003/11/07/QueryParserRules.html">Query Parser Rules</see>.
/// Note that a Lucene query selects on the field names and associated (indexed) tokenized terms, not
/// on the original fulltext(s) - the latter are not stored but rather thrown away immediately after
/// tokenization.
/// </para>
/// <para>
/// For some interesting background information on search technology, see Bob Wyman's <see href="http://bobwyman.pubsub.com/main/2005/05/mary_hodder_poi.html">Prospective
/// Search</see>, Jim Gray's <see href="http://www.acmqueue.org/modules.php?name=Content&amp;pa=showpage&amp;pid=293&amp;page=4">A
/// Call to Arms - Custom subscriptions</see>, and Tim Bray's <see href="http://www.tbray.org/ongoing/When/200x/2003/07/30/OnSearchTOC">On Search, the Series</see>.
/// </para>
/// <para>
/// <b>Example Usage</b> <br/>
/// </para>
/// <code>
/// Analyzer analyzer = new SimpleAnalyzer(version);
/// MemoryIndex index = new MemoryIndex();
/// index.addField("content", "Readings about Salmons and other select Alaska fishing Manuals", analyzer);
/// index.addField("author", "Tales of James", analyzer);
/// QueryParser parser = new QueryParser(version, "content", analyzer);
/// float score = index.search(parser.parse("+author:james +salmon~ +fish* manual~"));
/// if (score &gt; 0.0f) {
///     System.out.println("it's a match");
/// } else {
///     System.out.println("no match found");
/// }
/// System.out.println("indexData=" + index.toString());
/// </code>
/// <para>
/// <b>Example XQuery Usage</b>
/// </para>
/// <code>
/// (: An XQuery that finds all books authored by James that have something to do with "salmon fishing manuals", sorted by relevance :)
/// declare namespace lucene = "java:nux.xom.pool.FullTextUtil";
/// declare variable $query := "+salmon~ +fish* manual~"; (: any arbitrary Lucene query can go here :)
///
/// for $book in /books/book[author="James" and lucene:match(abstract, $query) &gt; 0.0]
/// let $score := lucene:match($book/abstract, $query)
/// order by $score descending
/// return $book
/// </code>
/// <para>
/// <b>Thread safety guarantees</b>
/// </para>
/// <para>
/// MemoryIndex is not normally thread-safe for adds or queries. However, queries are thread-safe
/// after <c>freeze()</c> has been called.
/// </para>
/// <para>
/// <b>Performance Notes</b>
/// </para>
/// <para>
/// Internally there's a new data structure geared towards efficient indexing and searching, plus
/// the necessary support code to seamlessly plug into the Lucene framework.
/// </para>
/// <para>
/// This class performs very well for very small texts (e.g. 10 chars) as well as for large texts
/// (e.g. 10 MB) and everything in between. Typically, it is about 10-100 times faster than
/// RAM-resident directory.
/// </para>
/// <para>
/// Note that other <c>Directory</c> implementations have particularly large efficiency
/// overheads for small to medium sized texts, both in time and space. Indexing a field with N tokens
/// takes O(N) in the best case, and O(N logN) in the worst case.
/// </para>
/// <para>
/// Example throughput of many simple term queries over a single MemoryIndex: ~500000 queries/sec
/// on a MacBook Pro, jdk 1.5.0_06, server VM. As always, your mileage may vary.
/// </para>
/// <para>
/// If you're curious about the whereabouts of bottlenecks, run java 1.5 with the non-perturbing
/// '-server -agentlib:hprof=cpu=samples,depth=10' flags, then study the trace log and correlate its
/// hotspot trailer with its call stack headers (see <see href="http://java.sun.com/developer/technicalArticles/Programming/HPROF.html">hprof tracing</see>).
/// </para>
/// </summary>
public class MemoryIndex
{
    internal class SlicedIntBlockPool : IntBlockPool
    {
        /// <summary>
        /// An array holding the offset into the <see cref="SlicedIntBlockPool.LevelSizeArray"/> to quickly
        /// navigate to the next slice level.
        /// </summary>
        private static readonly int[] NextLevelArray = new int[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 9 };

        /// <summary>
        /// An array holding the level sizes for int slices.
        /// </summary>
        private static readonly int[] LevelSizeArray = new int[] { 2, 4, 8, 16, 16, 32, 32, 64, 64, 128 };

        /// <summary>
        /// The first level size for new slices
        /// </summary>
        private static readonly int FirstLevelSize = LevelSizeArray[0];

        internal SlicedIntBlockPool(Allocator allocator) : base(allocator)
        {
        }

        /// <summary>
        /// For slices, buffers must be filled with zeros, so that we can find a slice's end based on a
        /// non-zero final value.
        /// </summary>
        private static bool AssertSliceBuffer(int[] buffer)
        {
            foreach (int value in buffer)
            {
                if (value != 0)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Creates a new int slice with the given starting size and returns the slices offset in the
        /// pool.
        /// </summary>
        /// <seealso cref="SliceReader"/>
        private int NewSlice(int size)
        {
            if (IntUpto > IntBlockSize - size)
            {
                NextBuffer();
                if (Asserts.Enabled && !AssertSliceBuffer(Buffer))
                    throw new InvalidOperationException("AssertSliceBuffer(Buffer)");
            }

            int upto = IntUpto;
            IntUpto += size;
            Buffer[IntUpto - 1] = 16;
            return upto;
        }

        /// <summary>
        /// Allocates a new slice from the given offset
        /// </summary>
        private int AllocSlice(int[] slice, int sliceOffset)
        {
            int level = slice[sliceOffset] & 15;
            int newLevel = NextLevelArray[level];
            int newSize = LevelSizeArray[newLevel];
            // Maybe allocate another block
            if (IntUpto > IntBlockSize - newSize)
            {
                NextBuffer();
                if (Asserts.Enabled && !AssertSliceBuffer(Buffer))
                    throw new InvalidOperationException("AssertSliceBuffer(Buffer)");
            }

            int newUpto = IntUpto;
            int offset = newUpto + IntOffset;
            IntUpto += newSize;
            // Write forwarding address at end of last slice:
            slice[sliceOffset] = offset;

            // Write new level:
            Buffer[IntUpto - 1] = 16 | newLevel;

            return newUpto;
        }

        /// <summary>
        /// A <see cref="SliceWriter"/> that allows to write multiple integer slices into a given <see cref="IntBlockPool"/>.
        /// </summary>
        /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
        /// <seealso cref="SliceReader"/>
        internal class SliceWriter
        {
            private int offset;
            private readonly SlicedIntBlockPool slicedIntBlockPool;

            public SliceWriter(SlicedIntBlockPool slicedIntBlockPool)
            {
                this.slicedIntBlockPool = slicedIntBlockPool;
            }

            public virtual void Reset(int sliceOffset)
            {
                this.offset = sliceOffset;
            }

            /// <summary>
            /// Writes the given value into the slice and resizes the slice if needed
            /// </summary>
            public virtual void WriteInt(int value)
            {
                int[] ints = slicedIntBlockPool.Buffers[offset >> IntBlockShift];
                if (Asserts.Enabled && !(ints != null))
                    throw new InvalidOperationException("ints!=null");
                int relativeOffset = offset & IntBlockMask;
                if (ints[relativeOffset] != 0)
                {
                    // End of slice; allocate a new one
                    relativeOffset = slicedIntBlockPool.AllocSlice(ints, relativeOffset);
                    ints = slicedIntBlockPool.Buffer;
                    offset = relativeOffset + slicedIntBlockPool.IntOffset;
                }

                ints[relativeOffset] = value;
                offset++;
            }

            /// <summary>
            /// starts a new slice and returns the start offset. The returned value should be used as the
            /// start offset to initialize a <see cref="SliceReader"/>.
            /// </summary>
            public virtual int StartNewSlice()
            {
                return offset = slicedIntBlockPool.NewSlice(FirstLevelSize) + slicedIntBlockPool.IntOffset;
            }

            /// <summary>
            /// Returns the offset of the currently written slice. The returned value should be used as the
            /// end offset to initialize a <see cref="SliceReader"/> once this slice is fully written or to reset
            /// the writer if another slice needs to be written.
            /// </summary>
            public virtual int CurrentOffset => offset;
        }

        /// <summary>
        /// A <see cref="SliceReader"/> that can read int slices written by a <see cref="SliceWriter"/>
        /// </summary>
        /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
        internal class SliceReader
        {
            private readonly SlicedIntBlockPool slicedIntBlockPool;
            private int upto;
            private int bufferUpto;
            private int bufferOffset;
            private int[] buffer;
            private int limit;
            private int level;
            private int end;

            /// <summary>
            /// Creates a new <see cref="SliceReader"/> on the given pool
            /// </summary>
            public SliceReader(SlicedIntBlockPool slicedIntBlockPool)
            {
                this.slicedIntBlockPool = slicedIntBlockPool;
            }

            /// <summary>
            /// Resets the reader to a slice give the slices absolute start and end offset in the pool
            /// </summary>
            public virtual void Reset(int startOffset, int endOffset)
            {
                bufferUpto = startOffset / IntBlockSize;
                bufferOffset = bufferUpto * IntBlockSize;
                this.end = endOffset;
                level = 0;

                buffer = slicedIntBlockPool.Buffers[bufferUpto];
                upto = startOffset & IntBlockMask;
                int firstSize = LevelSizeArray[0];
                if (startOffset + firstSize >= endOffset)
                {
                    // There is only this one slice to read
                    limit = endOffset & IntBlockMask;
                }
                else
                {
                    limit = upto + firstSize - 1;
                }
            }

            /// <summary>
            /// Returns <c>true</c> iff the current slice is fully read. If this method returns
            /// <c>true</c> <see cref="SliceReader.ReadInt()"/> should not be called again on this slice.
            /// </summary>
            public virtual bool EndOfSlice()
            {
                if (Asserts.Enabled && !(upto + bufferOffset <= end))
                    throw new InvalidOperationException("upto+bufferOffset<=end");
                return upto + bufferOffset == end;
            }

            /// <summary>
            /// Reads the next int from the current slice and returns it.
            /// </summary>
            /// <seealso cref="SliceReader.EndOfSlice()"/>
            public virtual int ReadInt()
            {
                if (Asserts.Enabled && !(!EndOfSlice()))
                    throw new InvalidOperationException("!EndOfSlice()");
                if (Asserts.Enabled && !(upto <= limit))
                    throw new InvalidOperationException("upto<=limit");
                if (upto == limit)
                    NextSlice();
                return buffer[upto++];
            }

            private void NextSlice()
            {
                // Skip to our next slice
                int nextIndex = buffer[limit];
                level = NextLevelArray[level];
                int newSize = LevelSizeArray[level];

                bufferUpto = nextIndex / IntBlockSize;
                bufferOffset = bufferUpto * IntBlockSize;

                buffer = slicedIntBlockPool.Buffers[bufferUpto];
                upto = nextIndex & IntBlockMask;

                if (nextIndex + newSize >= end)
                {
                    // We are advancing to the final slice
                    if (Asserts.Enabled && !(end - nextIndex > 0))
                        throw new InvalidOperationException("end-nextIndex>0");
                    limit = end - bufferOffset;
                }
                else
                {
                    // This is not the final slice (subtract 4 for the
                    // forwarding address at the end of this new slice)
                    limit = upto + newSize - 1;
                }
            }
        }
    }

    private static readonly bool Debug = false;

    /// <summary>
    /// info for each field: Map&lt;String fieldName, Info field&gt;
    /// </summary>
    private readonly TreeMap<string, Info> fields = new TreeMap<string, Info>();

    private readonly bool storeOffsets;
    private readonly bool storePayloads;

    private readonly ByteBlockPool byteBlockPool;
    private readonly SlicedIntBlockPool slicedIntBlockPool;
    private readonly SlicedIntBlockPool.SliceWriter postingsWriter;
    private readonly BytesRefArray payloadsBytesRefs; // non null only when storePayloads

    private Counter bytesUsed;

    private bool frozen = false;

    private Similarity normSimilarity = IndexSearcher.DefaultSimilarity;

    private FieldType defaultFieldType = new FieldType();

    /// <summary>
    /// Constructs an empty instance that will not store offsets or payloads.
    /// </summary>
    public MemoryIndex() : this(false)
    {
    }

    /// <summary>
    /// Constructs an empty instance that can optionally store the start and end character offset of
    /// each token term in the text. This can be useful for highlighting of hit locations with the
    /// Lucene highlighter package. But it will not store payloads; use another constructor for that.
    /// </summary>
    /// <param name="storeOffsets">whether or not to store the start and end character offset of each token
    ///     term in the text</param>
    public MemoryIndex(bool storeOffsets) : this(storeOffsets, false)
    {
    }

    /// <summary>
    /// Constructs an empty instance with the option of storing offsets and payloads.
    /// </summary>
    /// <param name="storeOffsets">store term offsets at each position</param>
    /// <param name="storePayloads">store term payloads at each position</param>
    public MemoryIndex(bool storeOffsets, bool storePayloads) : this(storeOffsets, storePayloads, 0)
    {
    }

    /// <summary>
    /// Expert: This constructor accepts an upper limit for the number of bytes that should be reused
    /// if this instance is <see cref="Reset()"/>. The payload storage, if used, is unaffected by
    /// maxReusuedBytes, however.
    /// </summary>
    /// <param name="storeOffsets"><c>true</c> if offsets should be stored</param>
    /// <param name="storePayloads"><c>true</c> if payloads should be stored</param>
    /// <param name="maxReusedBytes">the number of bytes that should remain in the internal memory pools after
    ///     <see cref="Reset()"/> is called</param>
    internal MemoryIndex(bool storeOffsets, bool storePayloads, long maxReusedBytes)
    {
        this.storeOffsets = storeOffsets;
        this.storePayloads = storePayloads;
        this.defaultFieldType.IndexOptions = storeOffsets ? IndexOptions.DocsAndFreqsAndPositionsAndOffsets : IndexOptions.DocsAndFreqsAndPositions;
        this.defaultFieldType.StoreTermVectors = true;
        this.bytesUsed = Counter.NewCounter();
        int maxBufferedByteBlocks = (int)((maxReusedBytes / 2) / ByteBlockPool.ByteBlockSize);
        int maxBufferedIntBlocks = (int)((maxReusedBytes - (maxBufferedByteBlocks * (long)ByteBlockPool.ByteBlockSize)) / (SlicedIntBlockPool.IntBlockSize * (long)sizeof(int)));
        if (Asserts.Enabled && !((maxBufferedByteBlocks * ByteBlockPool.ByteBlockSize) + (maxBufferedIntBlocks * SlicedIntBlockPool.IntBlockSize * sizeof(int)) <= maxReusedBytes))
            throw new InvalidOperationException("(maxBufferedByteBlocks*ByteBlockPool.ByteBlockSize)+(maxBufferedIntBlocks*SlicedIntBlockPool.IntBlockSize*sizeof(int))<=maxReusedBytes");
        byteBlockPool = new ByteBlockPool(new RecyclingByteBlockAllocator(maxBufferedByteBlocks, bytesUsed));
        slicedIntBlockPool = new SlicedIntBlockPool(new RecyclingIntBlockAllocator(SlicedIntBlockPool.IntBlockSize, maxBufferedIntBlocks, bytesUsed));
        postingsWriter = new SlicedIntBlockPool.SliceWriter(slicedIntBlockPool);
        // TODO refactor BytesRefArray to allow us to apply maxReusedBytes option
        payloadsBytesRefs = storePayloads ? new BytesRefArray(bytesUsed) : null;
    }

    /// <summary>
    /// Convenience method; Tokenizes the given field text and adds the resulting terms to the index;
    /// Equivalent to adding an indexed non-keyword Lucene <see cref="Lucene.Documents.Field"/>
    /// that is tokenized, not stored, termVectorStored with positions (or termVectorStored with
    /// positions and offsets),
    /// </summary>
    /// <param name="fieldName">a name to be associated with the text</param>
    /// <param name="text">the text to tokenize and index.</param>
    /// <param name="analyzer">the analyzer to use for tokenization</param>
    public virtual void AddField(string fieldName, string text, Analyzer analyzer)
    {
        if (fieldName == null)
            throw new ArgumentException("fieldName must not be null");
        if (text == null)
            throw new ArgumentException("text must not be null");
        if (analyzer == null)
            throw new ArgumentException("analyzer must not be null");

        TokenStream stream = analyzer.GetTokenStream(fieldName, text);
        StoreTerms(GetInfo(fieldName, defaultFieldType), stream, analyzer.GetPositionIncrementGap(fieldName), analyzer.GetOffsetGap(fieldName));
    }

    /// <summary>
    /// Builds a MemoryIndex from a lucene <see cref="Document"/> using an analyzer
    /// </summary>
    /// <param name="document">the document to index</param>
    /// <param name="analyzer">the analyzer to use</param>
    /// <returns>a MemoryIndex</returns>
    public static MemoryIndex FromDocument(IEnumerable<IIndexableField> document, Analyzer analyzer)
    {
        return FromDocument(document, analyzer, false, false, 0);
    }

    /// <summary>
    /// Builds a MemoryIndex from a lucene <see cref="Document"/> using an analyzer
    /// </summary>
    /// <param name="document">the document to index</param>
    /// <param name="analyzer">the analyzer to use</param>
    /// <param name="storeOffsets"><c>true</c> if offsets should be stored</param>
    /// <param name="storePayloads"><c>true</c> if payloads should be stored</param>
    /// <returns>a MemoryIndex</returns>
    public static MemoryIndex FromDocument(IEnumerable<IIndexableField> document, Analyzer analyzer, bool storeOffsets, bool storePayloads)
    {
        return FromDocument(document, analyzer, storeOffsets, storePayloads, 0);
    }

    /// <summary>
    /// Builds a MemoryIndex from a lucene <see cref="Document"/> using an analyzer
    /// </summary>
    /// <param name="document">the document to index</param>
    /// <param name="analyzer">the analyzer to use</param>
    /// <param name="storeOffsets"><c>true</c> if offsets should be stored</param>
    /// <param name="storePayloads"><c>true</c> if payloads should be stored</param>
    /// <param name="maxReusedBytes">the number of bytes that should remain in the internal memory pools after
    ///     <see cref="Reset()"/> is called</param>
    /// <returns>a MemoryIndex</returns>
    public static MemoryIndex FromDocument(IEnumerable<IIndexableField> document, Analyzer analyzer, bool storeOffsets, bool storePayloads, long maxReusedBytes)
    {
        MemoryIndex mi = new MemoryIndex(storeOffsets, storePayloads, maxReusedBytes);
        foreach (IIndexableField field in document)
        {
            mi.AddField(field, analyzer);
        }

        return mi;
    }

    /// <summary>
    /// Convenience method; Creates and returns a token stream that generates a token for each keyword
    /// in the given collection, "as is", without any transforming text analysis. The resulting token
    /// stream can be fed into <see cref="AddField(string, TokenStream)"/>, perhaps wrapped into another
    /// <see cref="Lucene.Analysis.TokenFilter"/>, as desired.
    /// </summary>
    /// <param name="keywords">the keywords to generate tokens for</param>
    /// <returns>the corresponding token stream</returns>
    public virtual TokenStream KeywordTokenStream<T>(ICollection<T> keywords)
    {
        // TODO: deprecate & move this method into AnalyzerUtil?
        if (keywords == null)
            throw new ArgumentException("keywords must not be null");

        return new AnonymousTokenStream<T>(keywords);
    }

    private sealed class AnonymousTokenStream<T> : TokenStream
    {
        private readonly IEnumerator<T> iter;
        private int start = 0;
        private readonly ICharTermAttribute termAtt;
        private readonly IOffsetAttribute offsetAtt;

        public AnonymousTokenStream(ICollection<T> keywords)
        {
            iter = keywords.GetEnumerator();
            termAtt = AddAttribute<ICharTermAttribute>();
            offsetAtt = AddAttribute<IOffsetAttribute>();
        }

        public override bool IncrementToken()
        {
            if (!iter.MoveNext())
                return false;

            T obj = iter.Current;
            if (obj == null)
                throw new ArgumentException("keyword must not be null");

            string term = JavaText.Format(obj);
            ClearAttributes();
            termAtt.SetEmpty().Append(term);
            offsetAtt.SetOffset(start, start + termAtt.Length);
            start += term.Length + 1; // separate words by 1 (blank) character
            return true;
        }
    }

    /// <summary>
    /// Adds a lucene <see cref="IIndexableField"/> to the MemoryIndex using the provided analyzer. Also
    /// stores doc values based on <see cref="IIndexableFieldType.DocValuesType"/> if set.
    /// </summary>
    /// <param name="field">the field to add</param>
    /// <param name="analyzer">the analyzer to use for term analysis</param>
    public virtual void AddField(IIndexableField field, Analyzer analyzer)
    {
        Info info = GetInfo(field.Name, field.FieldType);

        int offsetGap;
        TokenStream tokenStream;
        int positionIncrementGap;
        if (analyzer != null)
        {
            offsetGap = analyzer.GetOffsetGap(field.Name);
            tokenStream = field.GetTokenStream(analyzer, null);
            positionIncrementGap = analyzer.GetPositionIncrementGap(field.Name);
        }
        else
        {
            offsetGap = 1;
            tokenStream = field.GetTokenStream(null, null);
            positionIncrementGap = 0;
        }

        if (tokenStream != null)
        {
            StoreTerms(info, tokenStream, positionIncrementGap, offsetGap);
        }
        else if (field.FieldType.IndexOptions.Subsumes(IndexOptions.Docs))
        {
            BytesRef binaryValue = field.BinaryValue;
            if (binaryValue == null)
            {
                throw new ArgumentException("Indexed field must provide a TokenStream or a binary value");
            }

            StoreTerm(info, binaryValue);
        }

        DocValuesType docValuesType = field.FieldType.DocValuesType;
        object docValuesValue;
        switch (docValuesType)
        {
            case DocValuesType.None:
                docValuesValue = null;
                break;
            case DocValuesType.Binary:
            case DocValuesType.Sorted:
            case DocValuesType.SortedSet:
                docValuesValue = field.BinaryValue;
                break;
            case DocValuesType.Numeric:
            case DocValuesType.SortedNumeric:
                docValuesValue = field.NumericValue;
                break;
            default:
                throw new NotSupportedException("unknown doc values type [" + docValuesType.Name() + "]");
        }

        if (docValuesValue != null)
        {
            StoreDocValues(info, docValuesType, docValuesValue);
        }

        if (field.FieldType.PointDimensionCount > 0)
        {
            StorePointValues(info, field.BinaryValue);
        }

        if (field.FieldType.IsStored)
        {
            StoreValues(info, field);
        }

        if (field.FieldType.VectorDimension > 0)
        {
            StoreVectorValues(info, field);
        }
    }

    /// <summary>
    /// Iterates over the given token stream and adds the resulting terms to the index; Equivalent to
    /// adding a tokenized, indexed, termVectorStored, unstored, Lucene <see cref="Lucene.Documents.Field"/>. Finally closes the token stream. Note that untokenized
    /// keywords can be added with this method via <see cref="KeywordTokenStream{T}(ICollection{T})"/>, the Lucene
    /// <c>KeywordTokenizer</c> or similar utilities.
    /// </summary>
    /// <param name="fieldName">a name to be associated with the text</param>
    /// <param name="stream">the token stream to retrieve tokens from.</param>
    public virtual void AddField(string fieldName, TokenStream stream)
    {
        AddField(fieldName, stream, 0);
    }

    /// <summary>
    /// Iterates over the given token stream and adds the resulting terms to the index; Equivalent to
    /// adding a tokenized, indexed, termVectorStored, unstored, Lucene <see cref="Lucene.Documents.Field"/>. Finally closes the token stream. Note that untokenized
    /// keywords can be added with this method via <see cref="KeywordTokenStream{T}(ICollection{T})"/>, the Lucene
    /// <c>KeywordTokenizer</c> or similar utilities.
    /// </summary>
    /// <param name="fieldName">a name to be associated with the text</param>
    /// <param name="stream">the token stream to retrieve tokens from.</param>
    /// <param name="positionIncrementGap">the position increment gap if fields with the same name are added
    ///     more than once</param>
    public virtual void AddField(string fieldName, TokenStream stream, int positionIncrementGap)
    {
        AddField(fieldName, stream, positionIncrementGap, 1);
    }

    /// <summary>
    /// Iterates over the given token stream and adds the resulting terms to the index; Equivalent to
    /// adding a tokenized, indexed, termVectorStored, unstored, Lucene <see cref="Lucene.Documents.Field"/>. Finally closes the token stream. Note that untokenized
    /// keywords can be added with this method via <see cref="KeywordTokenStream{T}(ICollection{T})"/>, the Lucene
    /// <c>KeywordTokenizer</c> or similar utilities.
    /// </summary>
    /// <param name="fieldName">a name to be associated with the text</param>
    /// <param name="tokenStream">the token stream to retrieve tokens from. It's guaranteed to be closed no
    ///     matter what.</param>
    /// <param name="positionIncrementGap">the position increment gap if fields with the same name are added
    ///     more than once</param>
    /// <param name="offsetGap">the offset gap if fields with the same name are added more than once</param>
    public virtual void AddField(string fieldName, TokenStream tokenStream, int positionIncrementGap, int offsetGap)
    {
        Info info = GetInfo(fieldName, defaultFieldType);
        StoreTerms(info, tokenStream, positionIncrementGap, offsetGap);
    }

    private Info GetInfo(string fieldName, IIndexableFieldType fieldType)
    {
        if (frozen)
        {
            throw new ArgumentException("Cannot call addField() when MemoryIndex is frozen");
        }

        if (fieldName == null)
        {
            throw new ArgumentException("fieldName must not be null");
        }

        Info info = fields.GetValueOrDefault(fieldName);
        if (info == null)
        {
            fields.Put(fieldName, info = new Info(this, CreateFieldInfo(fieldName, fields.Count, fieldType), byteBlockPool));
        }

        if (fieldType.PointDimensionCount != info.fieldInfo.PointDimensionCount)
        {
            if (fieldType.PointDimensionCount > 0)
                info.fieldInfo.SetPointDimensions(fieldType.PointDimensionCount, fieldType.PointIndexDimensionCount, fieldType.PointNumBytes);
        }

        if (fieldType.DocValuesType != info.fieldInfo.DocValuesType)
        {
            if (fieldType.DocValuesType != DocValuesType.None)
                info.fieldInfo.DocValuesType = fieldType.DocValuesType;
        }

        return info;
    }

    private FieldInfo CreateFieldInfo(string fieldName, int ord, IIndexableFieldType fieldType)
    {
        IndexOptions indexOptions = storeOffsets ? IndexOptions.DocsAndFreqsAndPositionsAndOffsets : IndexOptions.DocsAndFreqsAndPositions;
        return new FieldInfo(fieldName, ord, fieldType.StoreTermVectors, fieldType.OmitNorms, storePayloads, indexOptions, fieldType.DocValuesType, fieldType.DocValuesSkipIndexType, -1, Collections.EmptyMap<string, string>(), fieldType.PointDimensionCount, fieldType.PointIndexDimensionCount, fieldType.PointNumBytes, fieldType.VectorDimension, fieldType.VectorEncoding, fieldType.VectorSimilarityFunction, false, false);
    }

    private void StorePointValues(Info info, BytesRef pointValue)
    {
        if (info.pointValues == null)
        {
            info.pointValues = new BytesRef[4];
        }

        info.pointValues = ArrayUtil.Grow(info.pointValues, info.pointValuesCount + 1);
        info.pointValues[info.pointValuesCount++] = BytesRef.DeepCopyOf(pointValue);
    }

    private void StoreVectorValues(Info info, IIndexableField vectorField)
    {
        if (Asserts.Enabled && !(vectorField is KnnFloatVectorField || vectorField is KnnByteVectorField))
            throw new InvalidOperationException("vectorFieldisKnnFloatVectorField||vectorFieldisKnnByteVectorField");
        switch (info.fieldInfo.VectorEncoding)
        {
            case VectorEncoding.Byte:
                {
                    if (vectorField is KnnByteVectorField byteVectorField)
                    {
                        if (info.byteVectorCount == 1)
                        {
                            throw new ArgumentException("Only one value per field allowed for byte vector field [" + vectorField.Name + "]");
                        }

                        info.byteVectorCount++;
                        if (info.byteVectorValues == null)
                        {
                            info.byteVectorValues = new byte[1][];
                        }

                        info.byteVectorValues[0] = ArrayUtil.CopyOfSubArray(byteVectorField.VectorValue, 0, info.fieldInfo.VectorDimension);
                        return;
                    }

                    throw new ArgumentException("Field [" + vectorField.Name + "] is not a byte vector field, but the field info is configured for byte vectors");
                }
            case VectorEncoding.Float16:
                {
                    if (vectorField is KnnFloat16VectorField float16VectorField)
                    {
                        if (info.float16VectorCount == 1)
                        {
                            throw new ArgumentException("Only one value per field allowed for float16 vector field [" + vectorField.Name + "]");
                        }

                        info.float16VectorCount++;
                        if (info.float16VectorValues == null)
                        {
                            info.float16VectorValues = new short[1][];
                        }

                        info.float16VectorValues[0] = ArrayUtil.CopyOfSubArray(float16VectorField.VectorValue, 0, info.fieldInfo.VectorDimension);
                        return;
                    }

                    throw new ArgumentException("Field [" + vectorField.Name + "] is not a float16 vector field, but the field info is configured for float16 vectors");
                }
            case VectorEncoding.Float32:
                {
                    if (vectorField is KnnFloatVectorField floatVectorField)
                    {
                        if (info.floatVectorCount == 1)
                        {
                            throw new ArgumentException("Only one value per field allowed for float vector field [" + vectorField.Name + "]");
                        }

                        info.floatVectorCount++;
                        if (info.floatVectorValues == null)
                        {
                            info.floatVectorValues = new float[1][];
                        }

                        info.floatVectorValues[0] = ArrayUtil.CopyOfSubArray(floatVectorField.VectorValue, 0, info.fieldInfo.VectorDimension);
                        return;
                    }

                    throw new ArgumentException("Field [" + vectorField.Name + "] is not a float vector field, but the field info is configured for float vectors");
                }
        }
    }

    private void StoreValues(Info info, IIndexableField field)
    {
        if (info.storedValues == null)
        {
            info.storedValues = new List<object>();
        }

        BytesRef binaryValue = field.BinaryValue;
        if (binaryValue != null)
        {
            info.storedValues.Add(binaryValue);
            return;
        }

        Number numberValue = field.NumericValue;
        if (numberValue != null)
        {
            info.storedValues.Add(numberValue);
            return;
        }

        string stringValue = field.StringValue;
        if (stringValue != null)
        {
            info.storedValues.Add(stringValue);
        }
    }

    private void StoreDocValues(Info info, DocValuesType docValuesType, object docValuesValue)
    {
        string fieldName = info.fieldInfo.Name;
        DocValuesType existingDocValuesType = info.fieldInfo.DocValuesType;
        if (existingDocValuesType == DocValuesType.None)
        {
            // first time we add doc values for this field:
            info.fieldInfo = new FieldInfo(info.fieldInfo.Name, info.fieldInfo.Number, info.fieldInfo.HasTermVectors, info.fieldInfo.HasPayloads, info.fieldInfo.HasPayloads, info.fieldInfo.IndexOptions, docValuesType, DocValuesSkipIndexType.None, -1, info.fieldInfo.Attributes, info.fieldInfo.PointDimensionCount, info.fieldInfo.PointIndexDimensionCount, info.fieldInfo.PointNumBytes, info.fieldInfo.VectorDimension, info.fieldInfo.VectorEncoding, info.fieldInfo.VectorSimilarityFunction, info.fieldInfo.IsSoftDeletesField, info.fieldInfo.IsParentField);
        }
        else if (existingDocValuesType != docValuesType)
        {
            throw new ArgumentException("Can't add [" + docValuesType.Name() + "] doc values field [" + fieldName + "], because [" + existingDocValuesType.Name() + "] doc values field already exists");
        }

        switch (docValuesType)
        {
            case DocValuesType.Numeric:
                if (info.numericProducer.dvLongValues != null)
                {
                    throw new ArgumentException("Only one value per field allowed for [" + docValuesType.Name() + "] doc values field [" + fieldName + "]");
                }

                info.numericProducer.dvLongValues = new long[] { ((Number)docValuesValue).LongValue };
                info.numericProducer.count++;
                break;
            case DocValuesType.SortedNumeric:
                if (info.numericProducer.dvLongValues == null)
                {
                    info.numericProducer.dvLongValues = new long[4];
                }

                info.numericProducer.dvLongValues = ArrayUtil.Grow(info.numericProducer.dvLongValues, info.numericProducer.count + 1);
                info.numericProducer.dvLongValues[info.numericProducer.count++] = ((Number)docValuesValue).LongValue;
                break;
            case DocValuesType.Binary:
            case DocValuesType.Sorted:
                if (info.binaryProducer.dvBytesValuesSet != null)
                {
                    throw new ArgumentException("Only one value per field allowed for [" + docValuesType.Name() + "] doc values field [" + fieldName + "]");
                }

                info.binaryProducer.dvBytesValuesSet = ((BytesRef)docValuesValue).Clone();
                break;
            case DocValuesType.SortedSet:
                if (info.bytesRefHashProducer.dvBytesRefHashValuesSet == null)
                {
                    info.bytesRefHashProducer.dvBytesRefHashValuesSet = new BytesRefHash(byteBlockPool);
                }

                info.bytesRefHashProducer.dvBytesRefHashValuesSet.Add((BytesRef)docValuesValue);
                break;
            case DocValuesType.None:
            default:
                throw new NotSupportedException("unknown doc values type [" + docValuesType.Name() + "]");
        }
    }

    private void StoreTerm(Info info, BytesRef term)
    {
        info.numTokens++;
        int ord = info.terms.Add(term);
        if (ord < 0)
        {
            ord = -ord - 1;
            postingsWriter.Reset(info.sliceArray.end[ord]);
        }
        else
        {
            info.sliceArray.start[ord] = postingsWriter.StartNewSlice();
        }

        info.sliceArray.freq[ord]++;
        info.maxTermFrequency = Math.Max(info.maxTermFrequency, info.sliceArray.freq[ord]);
        info.sumTotalTermFreq++;
        postingsWriter.WriteInt(info.lastPosition++); // fake position
        if (storeOffsets)
        { // fake offsests
            postingsWriter.WriteInt(0);
            postingsWriter.WriteInt(0);
        }

        if (storePayloads)
        {
            postingsWriter.WriteInt(-1); // fake payload
        }

        info.sliceArray.end[ord] = postingsWriter.CurrentOffset;
    }

    private void StoreTerms(Info info, TokenStream tokenStream, int positionIncrementGap, int offsetGap)
    {
        int pos = -1;
        int offset = 0;
        if (info.numTokens > 0)
        {
            pos = info.lastPosition + positionIncrementGap;
            offset = info.lastOffset + offsetGap;
        }

        try
        {
            TokenStream stream = tokenStream;
            try
            {
                ITermToBytesRefAttribute termAtt = stream.GetAttribute<ITermToBytesRefAttribute>();
                IPositionIncrementAttribute posIncrAttribute = stream.AddAttribute<IPositionIncrementAttribute>();
                IOffsetAttribute offsetAtt = stream.AddAttribute<IOffsetAttribute>();
                IPayloadAttribute payloadAtt = storePayloads ? stream.AddAttribute<IPayloadAttribute>() : null;
                stream.Reset();

                while (stream.IncrementToken())
                {
                    //        if (DEBUG) System.err.println("token='" + term + "'");
                    info.numTokens++;
                    int posIncr = posIncrAttribute.PositionIncrement;
                    if (posIncr == 0)
                    {
                        info.numOverlapTokens++;
                    }

                    pos += posIncr;
                    int ord = info.terms.Add(termAtt.BytesRef);
                    if (ord < 0)
                    {
                        ord = (-ord) - 1;
                        postingsWriter.Reset(info.sliceArray.end[ord]);
                    }
                    else
                    {
                        info.sliceArray.start[ord] = postingsWriter.StartNewSlice();
                    }

                    info.sliceArray.freq[ord]++;
                    info.maxTermFrequency = Math.Max(info.maxTermFrequency, info.sliceArray.freq[ord]);
                    info.sumTotalTermFreq++;
                    postingsWriter.WriteInt(pos);
                    if (storeOffsets)
                    {
                        postingsWriter.WriteInt(offsetAtt.StartOffset + offset);
                        postingsWriter.WriteInt(offsetAtt.EndOffset + offset);
                    }

                    if (storePayloads)
                    {
                        BytesRef payload = payloadAtt.Payload;
                        int pIndex;
                        if (payload == null || payload.Length == 0)
                        {
                            pIndex = -1;
                        }
                        else
                        {
                            pIndex = payloadsBytesRefs.Append(payload);
                        }

                        postingsWriter.WriteInt(pIndex);
                    }

                    info.sliceArray.end[ord] = postingsWriter.CurrentOffset;
                }

                stream.End();
                if (info.numTokens > 0)
                {
                    info.lastPosition = pos;
                    info.lastOffset = offsetAtt.EndOffset + offset;
                }
            }
            catch (Exception t)
            {
                IOUtils.CloseWhileSuppressingExceptions(t, stream);
                throw;
            }

            stream.Dispose();
        }
        catch (IOException e)
        {
            throw new Exception(e.Message, e);
        }
    }

    /// <summary>
    /// Set the Similarity to be used for calculating field norms
    /// </summary>
    /// <param name="similarity">instance with custom <see cref="Similarity.ComputeNorm"/> implementation</param>
    public virtual void SetSimilarity(Similarity similarity)
    {
        if (frozen)
            throw new ArgumentException("Cannot set Similarity when MemoryIndex is frozen");
        if (this.normSimilarity == similarity)
        {
            return;
        }

        this.normSimilarity = similarity;
        // invalidate any cached norms that may exist
        foreach (Info info in fields.Values)
        {
            info.norm = null;
        }
    }

    /// <summary>
    /// Creates and returns a searcher that can be used to execute arbitrary Lucene queries and to
    /// collect the resulting query results as hits.
    /// </summary>
    /// <returns>a searcher</returns>
    public virtual IndexSearcher CreateSearcher()
    {
        MemoryIndexReader reader = new MemoryIndexReader(this);
        IndexSearcher searcher = new IndexSearcher(reader); // ensures no auto-close !!
        searcher.Similarity = normSimilarity;
        searcher.QueryCache = null;
        return searcher;
    }

    /// <summary>
    /// <para>
    /// Prepares the MemoryIndex for querying in a non-lazy way.
    /// </para>
    /// <para>
    /// After calling this you can query the MemoryIndex from multiple threads, but you cannot
    /// subsequently add new data.
    /// </para>
    /// </summary>
    public virtual void Freeze()
    {
        this.frozen = true;
        foreach (Info info in fields.Values)
        {
            info.Freeze();
        }
    }

    /// <summary>
    /// Convenience method that efficiently returns the relevance score by matching this index against
    /// the given Lucene query expression.
    /// </summary>
    /// <param name="query">an arbitrary Lucene query to run against this index</param>
    /// <returns>the relevance score of the matchmaking; A number in the range [0.0 .. 1.0], with 0.0
    ///     indicating no match. The higher the number the better the match.</returns>
    public virtual float Search(Query query)
    {
        if (query == null)
        {
            throw new ArgumentException("query must not be null");
        }

        IndexSearcher searcher = CreateSearcher();
        try
        {
            return searcher.Search(query, new AnonymousCollectorManager()).Value;
        }
        catch (IOException e)
        {
            throw new Exception(e.Message, e);
        }
    }

    private sealed class AnonymousCollectorManager() : ICollectorManager<ICollector, float?>
    {
        internal readonly float[] scores = new float[1]; // inits to 0.0f (no match)

        public ICollector NewCollector()
        {
            return new AnonymousSimpleCollector(this);
        }

        private sealed class AnonymousSimpleCollector(AnonymousCollectorManager pclass) : SimpleCollector
        {
            private Scorable scorer;

            public override void Collect(int doc)
            {
                pclass.scores[0] = scorer.Score();
            }

            public override void SetScorer(Scorable scorer)
            {
                this.scorer = scorer;
            }

            public override ScoreMode ScoreMode => ScoreMode.Complete;
        }

        public float? Reduce(ICollection<ICollector> collectors)
        {
            return scores[0];
        }
    }

    /// <summary>
    /// Returns a String representation of the index data for debugging purposes.
    /// </summary>
    /// <returns>the string representation</returns>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual string ToStringDebug()
    {
        StringBuilder result = new StringBuilder(256);
        int sumPositions = 0;
        int sumTerms = 0;
        BytesRef spare = new BytesRef();
        BytesRefBuilder payloadBuilder = storePayloads ? new BytesRefBuilder() : null;
        foreach (KeyValuePair<string, Info> entry in fields)
        {
            string fieldName = entry.Key;
            Info info = entry.Value;
            info.SortTerms();
            result.Append(fieldName).Append(":\n");
            SliceByteStartArray sliceArray = info.sliceArray;
            int numPositions = 0;
            SlicedIntBlockPool.SliceReader postingsReader = new SlicedIntBlockPool.SliceReader(slicedIntBlockPool);
            for (int j = 0; j < info.terms.Count; j++)
            {
                int ord = info.sortedTerms[j];
                info.terms.Get(ord, spare);
                int freq = sliceArray.freq[ord];
                result.Append("\t'").Append(spare).Append("':").Append(freq).Append(':');
                postingsReader.Reset(sliceArray.start[ord], sliceArray.end[ord]);
                result.Append(" [");
                int iters = storeOffsets ? 3 : 1;
                while (!postingsReader.EndOfSlice())
                {
                    result.Append("(");

                    for (int k = 0; k < iters; k++)
                    {
                        result.Append(postingsReader.ReadInt());
                        if (k < iters - 1)
                        {
                            result.Append(", ");
                        }
                    }

                    if (storePayloads)
                    {
                        int payloadIndex = postingsReader.ReadInt();
                        if (payloadIndex != -1)
                        {
                            result.Append(", ").Append(payloadsBytesRefs.Get(payloadBuilder, payloadIndex));
                        }
                    }

                    result.Append(")");

                    if (!postingsReader.EndOfSlice())
                    {
                        result.Append(", ");
                    }
                }

                result.Append("]");
                result.Append("\n");
                numPositions += freq;
            }

            result.Append("\tterms=").Append(info.terms.Count);
            result.Append(", positions=").Append(numPositions);
            result.Append("\n");
            sumPositions += numPositions;
            sumTerms += info.terms.Count;
        }

        result.Append("\nfields=").Append(fields.Count);
        result.Append(", terms=").Append(sumTerms);
        result.Append(", positions=").Append(sumPositions);
        return result.ToString();
    }

    /// <summary>
    /// Index data structure for a field; contains the tokenized term texts and their positions.
    /// </summary>
    private sealed class Info
    {
        private readonly MemoryIndex pclass;

        internal FieldInfo fieldInfo;

        internal long? norm;

        /// <summary>
        /// Term strings and their positions for this field: Map &lt;String termText, ArrayIntList
        /// positions&gt;
        /// </summary>
        internal BytesRefHash terms; // note unfortunate variable name class with Terms type

        internal SliceByteStartArray sliceArray;

        /// <summary>
        /// Terms sorted ascending by term text; computed on demand
        /// </summary>
        internal int[] sortedTerms;

        /// <summary>
        /// Number of added tokens for this field
        /// </summary>
        internal int numTokens;

        /// <summary>
        /// Number of overlapping tokens for this field
        /// </summary>
        internal int numOverlapTokens;

        internal long sumTotalTermFreq;

        internal int maxTermFrequency;

        /// <summary>
        /// the last position encountered in this field for multi field support
        /// </summary>
        internal int lastPosition;

        /// <summary>
        /// the last offset encountered in this field for multi field support
        /// </summary>
        internal int lastOffset;

        internal BytesRefHashDocValuesProducer bytesRefHashProducer;

        internal BinaryDocValuesProducer binaryProducer;

        internal NumericDocValuesProducer numericProducer;

        private bool preparedDocValuesAndPointValues;

        internal IList<object> storedValues;

        internal BytesRef[] pointValues;

        /// <summary>
        /// Number of float vectors added for this field
        /// </summary>
        internal int floatVectorCount;

        /// <summary>
        /// the float vectors added for this field
        /// </summary>
        internal float[][] floatVectorValues;

        /// <summary>
        /// the float16 vectors added for this field
        /// </summary>
        internal short[][] float16VectorValues;

        /// <summary>
        /// Number of byte vectors added for this field
        /// </summary>
        internal int byteVectorCount;

        /// <summary>
        /// Number of float16 vectors added for this field
        /// </summary>
        internal int float16VectorCount;

        /// <summary>
        /// the byte vectors added for this field
        /// </summary>
        internal byte[][] byteVectorValues;

        internal byte[] minPackedValue;

        internal byte[] maxPackedValue;

        internal int pointValuesCount;

        internal Info(MemoryIndex pclass, FieldInfo fieldInfo, ByteBlockPool byteBlockPool)
        {
            this.pclass = pclass;
            this.fieldInfo = fieldInfo;
            this.sliceArray = new SliceByteStartArray(BytesRefHash.DefaultCapacity);
            this.terms = new BytesRefHash(byteBlockPool, BytesRefHash.DefaultCapacity, sliceArray);

            this.bytesRefHashProducer = new BytesRefHashDocValuesProducer();
            this.binaryProducer = new BinaryDocValuesProducer();
            this.numericProducer = new NumericDocValuesProducer();
        }

        internal void Freeze()
        {
            SortTerms();
            PrepareDocValuesAndPointValues();
            _ = NormDocValues;
        }

        /// <summary>
        /// Sorts hashed terms into ascending order, reusing memory along the way. Note that sorting is
        /// lazily delayed until required (often it's not required at all). If a sorted view is required
        /// then hashing + sort + binary search is still faster and smaller than TreeMap usage (which
        /// would be an alternative and somewhat more elegant approach, apart from more sophisticated
        /// Tries / prefix trees).
        /// </summary>
        internal void SortTerms()
        {
            if (sortedTerms == null)
            {
                sortedTerms = terms.Sort();
            }
        }

        internal void PrepareDocValuesAndPointValues()
        {
            if (preparedDocValuesAndPointValues == false)
            {
                DocValuesType dvType = fieldInfo.DocValuesType;
                if (dvType == DocValuesType.Numeric || dvType == DocValuesType.SortedNumeric)
                {
                    numericProducer.PrepareForUsage();
                }

                if (dvType == DocValuesType.SortedSet)
                {
                    bytesRefHashProducer.PrepareForUsage();
                }

                if (pointValues != null)
                {
                    if (Asserts.Enabled && !(pointValues[0].Bytes.Length == pointValues[0].Length))
                        throw new InvalidOperationException("BytesRef should wrap a precise byte[], BytesRef.deepCopyOf() should take care of this");
                    int numDimensions = fieldInfo.PointDimensionCount;
                    int numBytesPerDimension = fieldInfo.PointNumBytes;
                    if (numDimensions == 1)
                    {
                        // PointInSetQuery.MergePointVisitor expects values to be visited in increasing order,
                        // this is a 1d optimization which has to be done here too. Otherwise we emit values
                        // out of order which causes mismatches.
                        Arrays.Sort(pointValues, 0, pointValuesCount);
                        minPackedValue = (byte[])pointValues[0].Bytes.Clone();
                        maxPackedValue = (byte[])pointValues[pointValuesCount - 1].Bytes.Clone();
                    }
                    else
                    {
                        minPackedValue = (byte[])pointValues[0].Bytes.Clone();
                        maxPackedValue = (byte[])pointValues[0].Bytes.Clone();
                        for (int i = 0; i < pointValuesCount; i++)
                        {
                            BytesRef pointValue = pointValues[i];
                            if (Asserts.Enabled && !(pointValue.Bytes.Length == pointValue.Length))
                                throw new InvalidOperationException("BytesRef should wrap a precise byte[], BytesRef.deepCopyOf() should take care of this");
                            for (int dim = 0; dim < numDimensions; ++dim)
                            {
                                int offset = dim * numBytesPerDimension;
                                if (Arrays.CompareUnsigned(pointValue.Bytes, offset, offset + numBytesPerDimension, minPackedValue, offset, offset + numBytesPerDimension) < 0)
                                {
                                    Array.Copy(pointValue.Bytes, offset, minPackedValue, offset, numBytesPerDimension);
                                }

                                if (Arrays.CompareUnsigned(pointValue.Bytes, offset, offset + numBytesPerDimension, maxPackedValue, offset, offset + numBytesPerDimension) > 0)
                                {
                                    Array.Copy(pointValue.Bytes, offset, maxPackedValue, offset, numBytesPerDimension);
                                }
                            }
                        }
                    }
                }

                preparedDocValuesAndPointValues = true;
            }
        }

        internal NumericDocValues NormDocValues
        {
            get
            {
                if (norm == null)
                {
                    FieldInvertState invertState = new FieldInvertState(Version.Latest.Major, fieldInfo.Name, fieldInfo.IndexOptions, lastPosition, numTokens, numOverlapTokens, 0, maxTermFrequency, terms.Count);
                    long value = pclass.normSimilarity.ComputeNorm(invertState);
                    if (Debug)
                        JavaSystem.Err.Println("MemoryIndexReader.norms: " + fieldInfo.Name + ":" + value + ":" + numTokens);
                    norm = value;
                }

                return NumericDocValues(norm.Value);
            }
        }
    }

    // Nested classes:
    private class MemoryDocValuesIterator
    {
        internal int doc = -1;

        internal virtual int Advance(int doc)
        {
            this.doc = doc;
            return DocId();
        }

        internal virtual int NextDoc()
        {
            doc++;
            return DocId();
        }

        internal virtual int DocId()
        {
            return doc > 0 ? DocIdSetIterator.NoMoreDocs : doc;
        }
    }

    private static SortedNumericDocValues NumericDocValues(long[] values, int count)
    {
        MemoryDocValuesIterator it = new MemoryDocValuesIterator();
        return new AnonymousSortedNumericDocValues(values, count, it);
    }

    private sealed class AnonymousSortedNumericDocValues(long[] values, int count, MemoryDocValuesIterator it) : SortedNumericDocValues
    {
        internal int ord = 0;

        public override long NextValue()
        {
            return values[ord++];
        }

        public override int DocValueCount => count;

        public override bool AdvanceExact(int target)
        {
            ord = 0;
            return it.Advance(target) == target;
        }

        public override int DocID => it.DocId();

        public override int NextDoc()
        {
            return it.NextDoc();
        }

        public override int Advance(int target)
        {
            return it.Advance(target);
        }

        public override long Cost => 1;
    }

    private static NumericDocValues NumericDocValues(long value)
    {
        MemoryDocValuesIterator it = new MemoryDocValuesIterator();
        return new AnonymousNumericDocValues(value, it);
    }

    private sealed class AnonymousNumericDocValues(long value, MemoryDocValuesIterator it) : NumericDocValues
    {
        public override long LongValue => value;

        public override bool AdvanceExact(int target)
        {
            return Advance(target) == target;
        }

        public override int DocID => it.DocId();

        public override int NextDoc()
        {
            return it.NextDoc();
        }

        public override int Advance(int target)
        {
            return it.Advance(target);
        }

        public override long Cost => 1;
    }

    private static SortedDocValues SortedDocValues(BytesRef value)
    {
        MemoryDocValuesIterator it = new MemoryDocValuesIterator();
        return new AnonymousSortedDocValues(value, it);
    }

    private sealed class AnonymousSortedDocValues(BytesRef value, MemoryDocValuesIterator it) : SortedDocValues
    {
        public override int OrdValue => 0;

        public override BytesRef LookupOrd(int ord)
        {
            return value;
        }

        public override int ValueCount => 1;

        public override bool AdvanceExact(int target)
        {
            return it.Advance(target) == target;
        }

        public override int DocID => it.DocId();

        public override int NextDoc()
        {
            return it.NextDoc();
        }

        public override int Advance(int target)
        {
            return it.Advance(target);
        }

        public override long Cost => 1;
    }

    private static SortedSetDocValues SortedSetDocValues(BytesRefHash values, int[] bytesIds)
    {
        MemoryDocValuesIterator it = new MemoryDocValuesIterator();
        BytesRef scratch = new BytesRef();
        return new AnonymousSortedSetDocValues(values, bytesIds, scratch, it);
    }

    private sealed class AnonymousSortedSetDocValues(BytesRefHash values, int[] bytesIds, BytesRef scratch, MemoryDocValuesIterator it) : SortedSetDocValues
    {
        internal int ord = 0;

        public override long NextOrd()
        {
            return ord++;
        }

        public override int DocValueCount => values.Count;

        public override BytesRef LookupOrd(long ord)
        {
            return values.Get(bytesIds[(int)ord], scratch);
        }

        public override long ValueCount => values.Count;

        public override bool AdvanceExact(int target)
        {
            ord = 0;
            return it.Advance(target) == target;
        }

        public override int DocID => it.DocId();

        public override int NextDoc()
        {
            return it.NextDoc();
        }

        public override int Advance(int target)
        {
            return it.Advance(target);
        }

        public override long Cost => 1;
    }

    private sealed class BinaryDocValuesProducer
    {
        internal BytesRef dvBytesValuesSet;
    }

    private sealed class BytesRefHashDocValuesProducer
    {
        internal BytesRefHash dvBytesRefHashValuesSet;
        internal int[] bytesIds;

        internal void PrepareForUsage()
        {
            bytesIds = dvBytesRefHashValuesSet.Sort();
        }
    }

    private sealed class NumericDocValuesProducer
    {
        internal long[] dvLongValues;
        internal int count;

        internal void PrepareForUsage()
        {
            Arrays.Sort(dvLongValues, 0, count);
        }
    }

    /// <summary>
    /// Search support for Lucene framework integration; implements all methods required by the Lucene
    /// IndexReader contracts.
    /// </summary>
    private sealed class MemoryIndexReader : LeafReader
    {
        private readonly MemoryIndex pclass;
        private readonly MemoryFields memoryFields;
        private readonly FieldInfos fieldInfos;

        internal MemoryIndexReader(MemoryIndex pclass)
        {
            this.pclass = pclass;
            memoryFields = new MemoryFields(pclass, pclass.fields);
            FieldInfo[] fieldInfosArr = new FieldInfo[pclass.fields.Count];

            int i = 0;
            foreach (Info info in pclass.fields.Values)
            {
                info.PrepareDocValuesAndPointValues();
                fieldInfosArr[i++] = info.fieldInfo;
            }

            fieldInfos = new FieldInfos(fieldInfosArr);
        }

        private Info GetInfoForExpectedDocValuesType(string fieldName, DocValuesType expectedType)
        {
            if (expectedType == DocValuesType.None)
            {
                return null;
            }

            Info info = pclass.fields.GetValueOrDefault(fieldName);
            if (info == null)
            {
                return null;
            }

            if (info.fieldInfo.DocValuesType != expectedType)
            {
                return null;
            }

            return info;
        }

        public override IBits LiveDocs => null;

        public override FieldInfos FieldInfos => fieldInfos;

        public override NumericDocValues GetNumericDocValues(string field)
        {
            Info info = GetInfoForExpectedDocValuesType(field, DocValuesType.Numeric);
            if (info == null)
            {
                return null;
            }

            return NumericDocValues(info.numericProducer.dvLongValues[0]);
        }

        public override BinaryDocValues GetBinaryDocValues(string field)
        {
            SortedDocValues @in = GetSortedDocValues(field, DocValuesType.Binary);
            if (@in == null)
            {
                return null;
            }
            // wraps a SortedDocValues and makes it look like its binary
            return new AnonymousBinaryDocValues(@in);
        }

        private sealed class AnonymousBinaryDocValues(SortedDocValues @in) : BinaryDocValues
        {
            public override BytesRef BinaryValue => @in.LookupOrd(@in.OrdValue);

            public override bool AdvanceExact(int target)
            {
                return @in.AdvanceExact(target);
            }

            public override int DocID => @in.DocID;

            public override int NextDoc()
            {
                return @in.NextDoc();
            }

            public override int Advance(int target)
            {
                return @in.Advance(target);
            }

            public override long Cost => @in.Cost;
        }

        public override SortedDocValues GetSortedDocValues(string field)
        {
            return GetSortedDocValues(field, DocValuesType.Sorted);
        }

        private SortedDocValues GetSortedDocValues(string field, DocValuesType docValuesType)
        {
            Info info = GetInfoForExpectedDocValuesType(field, docValuesType);
            if (info != null)
            {
                return SortedDocValues(info.binaryProducer.dvBytesValuesSet);
            }
            else
            {
                return null;
            }
        }

        public override SortedNumericDocValues GetSortedNumericDocValues(string field)
        {
            Info info = GetInfoForExpectedDocValuesType(field, DocValuesType.SortedNumeric);
            if (info != null)
            {
                return NumericDocValues(info.numericProducer.dvLongValues, info.numericProducer.count);
            }
            else
            {
                return null;
            }
        }

        public override SortedSetDocValues GetSortedSetDocValues(string field)
        {
            Info info = GetInfoForExpectedDocValuesType(field, DocValuesType.SortedSet);
            if (info != null)
            {
                return SortedSetDocValues(info.bytesRefHashProducer.dvBytesRefHashValuesSet, info.bytesRefHashProducer.bytesIds);
            }
            else
            {
                return null;
            }
        }

        public override DocValuesSkipper GetDocValuesSkipper(string field)
        {
            // Skipping isn't needed on a 1-doc index.
            return null;
        }

        public override PointValues GetPointValues(string fieldName)
        {
            Info info = pclass.fields.GetValueOrDefault(fieldName);
            if (info == null || info.pointValues == null)
            {
                return null;
            }

            return new MemoryIndexPointValues(info);
        }

        public override FloatVectorValues GetFloatVectorValues(string fieldName)
        {
            Info info = pclass.fields.GetValueOrDefault(fieldName);
            if (info == null || info.floatVectorValues == null)
            {
                return null;
            }

            return new MemoryFloatVectorValues(info);
        }

        public override Float16VectorValues GetFloat16VectorValues(string field)
        {
            Info info = pclass.fields.GetValueOrDefault(field);
            if (info == null || info.float16VectorValues == null)
            {
                return null;
            }

            return new MemoryFloat16VectorValues(info);
        }

        public override ByteVectorValues GetByteVectorValues(string fieldName)
        {
            Info info = pclass.fields.GetValueOrDefault(fieldName);
            if (info == null || info.byteVectorValues == null)
            {
                return null;
            }

            return new MemoryByteVectorValues(info);
        }

        public override void SearchNearestVectors(string field, float[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
        {
        }

        public override void SearchNearestVectors(string field, short[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
        {
        }

        public override void SearchNearestVectors(string field, byte[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
        {
        }

        public override void CheckIntegrity()
        {
            // no-op
        }

        public override Terms GetTerms(string field)
        {
            return memoryFields.GetTerms(field);
        }

        private class MemoryFields : Fields
        {
            private readonly MemoryIndex pclass;
            private readonly IReadOnlyDictionary<string, Info> fields;

            public MemoryFields(MemoryIndex pclass, IReadOnlyDictionary<string, Info> fields)
            {
                this.pclass = pclass;
                this.fields = fields;
            }

            public override IEnumerator<string> GetEnumerator()
            {
                return fields.Where(e => e.Value.numTokens > 0).Select(e => e.Key).GetEnumerator();
            }

            public override Terms GetTerms(string field)
            {
                Info info = fields.GetValueOrDefault(field);
                if (info == null || info.numTokens <= 0)
                {
                    return null;
                }

                return new AnonymousTerms(pclass, info);
            }

            private sealed class AnonymousTerms(MemoryIndex pclass, Info info) : Terms
            {
                public override TermsEnum GetIterator()
                {
                    return new MemoryTermsEnum(pclass, info);
                }

                public override long Count => info.terms.Count;

                public override long SumTotalTermFreq => info.sumTotalTermFreq;

                public override long SumDocFreq => info.terms.Count;

                public override int DocCount => Count > 0 ? 1 : 0;

                public override bool HasFreqs => true;

                public override bool HasOffsets => pclass.storeOffsets;

                public override bool HasPositions => true;

                public override bool HasPayloads => pclass.storePayloads;
            }

            public override int Count => fields.Count(e => e.Value.numTokens > 0);
        }

        private class MemoryTermsEnum : BaseTermsEnum
        {
            private readonly MemoryIndex pclass;
            private readonly Info info;
            private readonly BytesRef br = new BytesRef();
            internal int termUpto = -1;

            public MemoryTermsEnum(MemoryIndex pclass, Info info)
            {
                this.pclass = pclass;
                this.info = info;
                info.SortTerms();
            }

            private int BinarySearch(BytesRef b, BytesRef bytesRef, int low, int high, BytesRefHash hash, int[] ords)
            {
                int mid = 0;
                while (low <= high)
                {
                    mid = (low + high) >>> 1;
                    hash.Get(ords[mid], bytesRef);
                    int cmp = bytesRef.CompareTo(b);
                    if (cmp < 0)
                    {
                        low = mid + 1;
                    }
                    else if (cmp > 0)
                    {
                        high = mid - 1;
                    }
                    else
                    {
                        return mid;
                    }
                }

                if (Asserts.Enabled && !(bytesRef.CompareTo(b) != 0))
                    throw new InvalidOperationException("bytesRef.CompareTo(b)!=0");
                return -(low + 1);
            }

            public override bool SeekExact(BytesRef text)
            {
                termUpto = BinarySearch(text, br, 0, info.terms.Count - 1, info.terms, info.sortedTerms);
                return termUpto >= 0;
            }

            public override SeekStatus SeekCeil(BytesRef text)
            {
                termUpto = BinarySearch(text, br, 0, info.terms.Count - 1, info.terms, info.sortedTerms);
                if (termUpto < 0)
                { // not found; choose successor
                    termUpto = -termUpto - 1;
                    if (termUpto >= info.terms.Count)
                    {
                        return SeekStatus.End;
                    }
                    else
                    {
                        info.terms.Get(info.sortedTerms[termUpto], br);
                        return SeekStatus.NotFound;
                    }
                }
                else
                {
                    return SeekStatus.Found;
                }
            }

            public override void SeekExact(long ord)
            {
                if (Asserts.Enabled && !(ord < info.terms.Count))
                    throw new InvalidOperationException("ord<info.terms.Count");
                termUpto = (int)ord;
                info.terms.Get(info.sortedTerms[termUpto], br);
            }

            public override BytesRef Next()
            {
                termUpto++;
                if (termUpto >= info.terms.Count)
                {
                    return null;
                }
                else
                {
                    info.terms.Get(info.sortedTerms[termUpto], br);
                    return br;
                }
            }

            public override BytesRef Term => br;

            public override long Ord => termUpto;

            public override int DocFreq => 1;

            public override long TotalTermFreq => info.sliceArray.freq[info.sortedTerms[termUpto]];

            public override PostingsEnum GetPostings(PostingsEnum reuse, int flags)
            {
                if (reuse == null || !(reuse is MemoryPostingsEnum))
                {
                    reuse = new MemoryPostingsEnum(pclass);
                }

                int ord = info.sortedTerms[termUpto];
                return ((MemoryPostingsEnum)reuse).Reset(info.sliceArray.start[ord], info.sliceArray.end[ord], info.sliceArray.freq[ord]);
            }

            public override ImpactsEnum GetImpacts(int flags)
            {
                return new SlowImpactsEnum(GetPostings(null, flags));
            }

            public override void SeekExact(BytesRef term, TermState state)
            {
                if (Asserts.Enabled && !(state != null))
                    throw new InvalidOperationException("state!=null");
                this.SeekExact(((OrdTermState)state).Ord);
            }

            public override TermState GetTermState()
            {
                OrdTermState ts = new OrdTermState();
                ts.Ord = termUpto;
                return ts;
            }
        }

        private class MemoryPostingsEnum : PostingsEnum
        {
            private readonly MemoryIndex pclass;
            private readonly SlicedIntBlockPool.SliceReader sliceReader;
            private int posUpto; // for assert
            private bool hasNext;
            private int doc = -1;
            private int freq;
            private int startOffset;
            private int endOffset;
            private int payloadIndex;
            private readonly BytesRefBuilder payloadBuilder; // only non-null when storePayloads

            public MemoryPostingsEnum(MemoryIndex pclass)
            {
                this.pclass = pclass;
                this.sliceReader = new SlicedIntBlockPool.SliceReader(pclass.slicedIntBlockPool);
                this.payloadBuilder = pclass.storePayloads ? new BytesRefBuilder() : null;
            }

            public virtual PostingsEnum Reset(int start, int end, int freq)
            {
                this.sliceReader.Reset(start, end);
                posUpto = 0; // for assert
                hasNext = true;
                doc = -1;
                this.freq = freq;
                return this;
            }

            public override int DocID => doc;

            public override int NextDoc()
            {
                if (hasNext)
                {
                    hasNext = false;
                    return doc = 0;
                }
                else
                {
                    return doc = NoMoreDocs;
                }
            }

            public override int Advance(int target)
            {
                return SlowAdvance(target);
            }

            public override int Freq => freq;

            public override int NextPosition()
            {
                posUpto++;
                if (Asserts.Enabled && !(posUpto <= freq))
                    throw new InvalidOperationException("posUpto<=freq");
                if (Asserts.Enabled && !(!sliceReader.EndOfSlice()))
                    throw new InvalidOperationException(" stores offsets : " + startOffset);
                int pos = sliceReader.ReadInt();
                if (pclass.storeOffsets)
                {
                    // pos = sliceReader.readInt();
                    startOffset = sliceReader.ReadInt();
                    endOffset = sliceReader.ReadInt();
                }

                if (pclass.storePayloads)
                {
                    payloadIndex = sliceReader.ReadInt();
                }

                return pos;
            }

            public override int StartOffset => startOffset;

            public override int EndOffset => endOffset;

            public override BytesRef GetPayload()
            {
                if (payloadBuilder == null || payloadIndex == -1)
                {
                    return null;
                }

                return pclass.payloadsBytesRefs.Get(payloadBuilder, payloadIndex);
            }

            public override long Cost => 1;
        }

        private class MemoryIndexPointValues : PointValues
        {
            internal readonly Info info;

            internal MemoryIndexPointValues(Info info)
            {
                this.info = Objects.RequireNonNull(info);
                Objects.RequireNonNull(info.pointValues, "Field does not have points");
            }

            public override IPointTree GetPointTree()
            {
                return new AnonymousPointTree(this);
            }

            private sealed class AnonymousPointTree(MemoryIndexPointValues pclass) : IPointTree
            {
                public IPointTree Clone()
                {
                    return this;
                }

                object ICloneable.Clone() => Clone();

                public bool MoveToChild()
                {
                    return false;
                }

                public bool MoveToSibling()
                {
                    return false;
                }

                public bool MoveToParent()
                {
                    return false;
                }

                public byte[] MinPackedValue => pclass.info.minPackedValue;

                public byte[] MaxPackedValue => pclass.info.maxPackedValue;

                public long Count => pclass.info.pointValuesCount;

                public void VisitDocIDs(IntersectVisitor visitor)
                {
                    visitor.Grow(pclass.info.pointValuesCount);
                    for (int i = 0; i < pclass.info.pointValuesCount; i++)
                    {
                        visitor.Visit(0);
                    }
                }

                public void VisitDocValues(IntersectVisitor visitor)
                {
                    BytesRef[] values = pclass.info.pointValues;

                    visitor.Grow(pclass.info.pointValuesCount);
                    for (int i = 0; i < pclass.info.pointValuesCount; i++)
                    {
                        visitor.Visit(0, values[i].Bytes);
                    }
                }
            }

            public override byte[] MinPackedValue => info.minPackedValue;

            public override byte[] MaxPackedValue => info.maxPackedValue;

            public override int NumDimensions => info.fieldInfo.PointDimensionCount;

            public override int NumIndexDimensions => info.fieldInfo.PointDimensionCount;

            public override int BytesPerDimension => info.fieldInfo.PointNumBytes;

            public override long Count => info.pointValuesCount;

            public override int DocCount => 1;
        }

        public override TermVectors GetTermVectors()
        {
            return new AnonymousTermVectors(this);
        }

        private sealed class AnonymousTermVectors(MemoryIndexReader pclass) : TermVectors
        {
            public override Fields Get(int docID)
            {
                if (docID == 0)
                {
                    return pclass.memoryFields;
                }
                else
                {
                    return null;
                }
            }
        }

        public override int NumDocs
        {
            get
            {
                if (Debug)
                    JavaSystem.Err.Println("MemoryIndexReader.numDocs");
                return 1;
            }
        }

        public override int MaxDoc
        {
            get
            {
                if (Debug)
                    JavaSystem.Err.Println("MemoryIndexReader.maxDoc");
                return 1;
            }
        }

        public override StoredFields GetStoredFields()
        {
            return new AnonymousStoredFields(pclass);
        }

        private sealed class AnonymousStoredFields(MemoryIndex pclass) : StoredFields
        {
            public override void VisitDocument(int docID, StoredFieldVisitor visitor)
            {
                if (Debug)
                    JavaSystem.Err.Println("MemoryIndexReader.document");
                foreach (Info info in pclass.fields.Values)
                {
                    StoredFieldVisitor.Status status = visitor.NeedsField(info.fieldInfo);
                    if (status == StoredFieldVisitor.Status.Stop)
                    {
                        return;
                    }

                    if (status == StoredFieldVisitor.Status.No)
                    {
                        continue;
                    }

                    if (info.storedValues != null)
                    {
                        foreach (object value in info.storedValues)
                        {
                            if (value is BytesRef bytes)
                            {
                                visitor.BinaryField(info.fieldInfo, BytesRef.DeepCopyOf(bytes).Bytes);
                            }
                            else if (value is Number num)
                            {
                                Type type = num.UnderlyingType;
                                if (type == typeof(double))
                                {
                                    visitor.DoubleField(info.fieldInfo, num.DoubleValue);
                                }
                                else if (type == typeof(float))
                                {
                                    visitor.FloatField(info.fieldInfo, num.FloatValue);
                                }
                                else if (type == typeof(long))
                                {
                                    visitor.LongField(info.fieldInfo, num.LongValue);
                                }
                                else if (type == typeof(int))
                                {
                                    visitor.IntField(info.fieldInfo, num.IntValue);
                                }
                            }
                            else if (value is string s)
                            {
                                visitor.StringField(info.fieldInfo, s);
                            }
                        }
                    }
                }
            }
        }

        protected override void DoClose()
        {
            if (Debug)
                JavaSystem.Err.Println("MemoryIndexReader.doClose");
        }

        public override NumericDocValues GetNormValues(string field)
        {
            Info info = pclass.fields.GetValueOrDefault(field);
            if (info == null || info.fieldInfo.OmitsNorms)
            {
                return null;
            }

            return info.NormDocValues;
        }

        public override LeafMetaData MetaData => new LeafMetaData(Version.Latest.Major, Version.Latest, null, false);

        public override ICacheHelper CoreCacheHelper => null;

        public override ICacheHelper ReaderCacheHelper => null;
    }

    /// <summary>
    /// Resets the <see cref="MemoryIndex"/> to its initial state and recycles all internal buffers.
    /// </summary>
    public virtual void Reset()
    {
        fields.Clear();
        this.normSimilarity = IndexSearcher.DefaultSimilarity;
        byteBlockPool.Reset(false, false); // no need to 0-fill the buffers
        slicedIntBlockPool.Reset(true, false); // here must must 0-fill since we use slices
        if (payloadsBytesRefs != null)
        {
            payloadsBytesRefs.Clear();
        }

        this.frozen = false;
    }

    private sealed class SliceByteStartArray : DirectBytesStartArray
    {
        internal int[] start; // the start offset in the IntBlockPool per term
        internal int[] end; // the end pointer in the IntBlockPool for the postings slice per term
        internal int[] freq; // the term frequency

        public SliceByteStartArray(int initSize) : base(initSize)
        {
        }

        public override int[] Init()
        {
            int[] ord = base.Init();
            start = new int[ArrayUtil.Oversize(ord.Length, sizeof(int))];
            end = new int[ArrayUtil.Oversize(ord.Length, sizeof(int))];
            freq = new int[ArrayUtil.Oversize(ord.Length, sizeof(int))];
            if (Asserts.Enabled && !(start.Length >= ord.Length))
                throw new InvalidOperationException("start.Length>=ord.Length");
            if (Asserts.Enabled && !(end.Length >= ord.Length))
                throw new InvalidOperationException("end.Length>=ord.Length");
            if (Asserts.Enabled && !(freq.Length >= ord.Length))
                throw new InvalidOperationException("freq.Length>=ord.Length");
            return ord;
        }

        public override int[] Grow()
        {
            int[] ord = base.Grow();
            if (start.Length < ord.Length)
            {
                start = ArrayUtil.Grow(start, ord.Length);
                end = ArrayUtil.Grow(end, ord.Length);
                freq = ArrayUtil.Grow(freq, ord.Length);
            }

            if (Asserts.Enabled && !(start.Length >= ord.Length))
                throw new InvalidOperationException("start.Length>=ord.Length");
            if (Asserts.Enabled && !(end.Length >= ord.Length))
                throw new InvalidOperationException("end.Length>=ord.Length");
            if (Asserts.Enabled && !(freq.Length >= ord.Length))
                throw new InvalidOperationException("freq.Length>=ord.Length");
            return ord;
        }

        public override int[] Clear()
        {
            start = end = null;
            return base.Clear();
        }
    }

    private sealed class MemoryFloatVectorValues : FloatVectorValues
    {
        private readonly Info info;

        internal MemoryFloatVectorValues(Info info)
        {
            this.info = info;
        }

        public override int Dimension => info.fieldInfo.VectorDimension;

        public override int Count => info.floatVectorCount;

        public override float[] GetVectorValue(int ord)
        {
            if (ord == 0)
            {
                return info.floatVectorValues[0];
            }
            else
            {
                return null;
            }
        }

        public override DocIndexIterator GetIterator()
        {
            return CreateDenseIterator();
        }

        public override IVectorScorer GetScorer(float[] query)
        {
            if (query.Length != info.fieldInfo.VectorDimension)
            {
                throw new ArgumentException("query vector dimension " + query.Length + " does not match field dimension " + info.fieldInfo.VectorDimension);
            }

            MemoryFloatVectorValues vectorValues = new MemoryFloatVectorValues(info);
            DocIndexIterator iterator = vectorValues.GetIterator();
            return new AnonymousVectorScorer(this, iterator, vectorValues, query);
        }

        private sealed class AnonymousVectorScorer(MemoryFloatVectorValues pclass, DocIndexIterator iterator, MemoryFloatVectorValues vectorValues, float[] query) : IVectorScorer
        {
            public float Score()
            {
                if (Asserts.Enabled && !(iterator.DocID == 0))
                    throw new InvalidOperationException("iterator.DocID==0");
                return pclass.info.fieldInfo.VectorSimilarityFunction.Compare(vectorValues.GetVectorValue(0), query);
            }

            public DocIdSetIterator GetIterator()
            {
                return iterator;
            }
        }

        public override MemoryFloatVectorValues Copy()
        {
            return this;
        }
    }

    private sealed class MemoryFloat16VectorValues : Float16VectorValues
    {
        private readonly Info info;

        internal MemoryFloat16VectorValues(Info info)
        {
            this.info = info;
        }

        public override int Dimension => info.fieldInfo.VectorDimension;

        public override int Count => info.float16VectorCount;

        public override short[] GetVectorValue(int ord)
        {
            if (ord == 0)
            {
                return info.float16VectorValues[0];
            }
            else
            {
                return null;
            }
        }

        public override DocIndexIterator GetIterator()
        {
            return CreateDenseIterator();
        }

        public override IVectorScorer GetScorer(short[] query)
        {
            if (query.Length != info.fieldInfo.VectorDimension)
            {
                throw new ArgumentException("query vector dimension " + query.Length + " does not match field dimension " + info.fieldInfo.VectorDimension);
            }

            MemoryFloat16VectorValues vectorValues = new MemoryFloat16VectorValues(info);
            DocIndexIterator iterator = vectorValues.GetIterator();
            return new AnonymousVectorScorer1(this, iterator, vectorValues, query);
        }

        private sealed class AnonymousVectorScorer1(MemoryFloat16VectorValues pclass, DocIndexIterator iterator, MemoryFloat16VectorValues vectorValues, short[] query) : IVectorScorer
        {
            public float Score()
            {
                if (Asserts.Enabled && !(iterator.DocID == 0))
                    throw new InvalidOperationException("iterator.DocID==0");
                return pclass.info.fieldInfo.VectorSimilarityFunction.Compare(vectorValues.GetVectorValue(0), query);
            }

            public DocIdSetIterator GetIterator()
            {
                return iterator;
            }
        }

        public override MemoryFloat16VectorValues Copy()
        {
            return this;
        }
    }

    private sealed class MemoryByteVectorValues : ByteVectorValues
    {
        private readonly Info info;

        internal MemoryByteVectorValues(Info info)
        {
            this.info = info;
        }

        public override int Dimension => info.fieldInfo.VectorDimension;

        public override int Count => info.byteVectorCount;

        public override byte[] GetVectorValue(int ord)
        {
            if (ord == 0)
            {
                return info.byteVectorValues[0];
            }
            else
            {
                return null;
            }
        }

        public override DocIndexIterator GetIterator()
        {
            return CreateDenseIterator();
        }

        public override IVectorScorer GetScorer(byte[] query)
        {
            if (query.Length != info.fieldInfo.VectorDimension)
            {
                throw new ArgumentException("query vector dimension " + query.Length + " does not match field dimension " + info.fieldInfo.VectorDimension);
            }

            MemoryByteVectorValues vectorValues = new MemoryByteVectorValues(info);
            DocIndexIterator iterator = vectorValues.GetIterator();
            return new AnonymousVectorScorer2(this, iterator, vectorValues, query);
        }

        private sealed class AnonymousVectorScorer2(MemoryByteVectorValues pclass, DocIndexIterator iterator, MemoryByteVectorValues vectorValues, byte[] query) : IVectorScorer
        {
            public float Score()
            {
                if (Asserts.Enabled && !(iterator.DocID == 0))
                    throw new InvalidOperationException("iterator.DocID==0");
                return pclass.info.fieldInfo.VectorSimilarityFunction.Compare(vectorValues.GetVectorValue(0), query);
            }

            public DocIdSetIterator GetIterator()
            {
                return iterator;
            }
        }

        public override MemoryByteVectorValues Copy()
        {
            return this;
        }
    }
}
