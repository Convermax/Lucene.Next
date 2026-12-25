// The Java side of index-check.cs: the same documents, the same questions, the same lines of output. What one of the two does, the other does
// at the same place.

import java.io.BufferedReader;
import java.io.IOException;
import java.io.PrintStream;
import java.io.StringReader;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;
import org.apache.lucene.analysis.Analyzer;
import org.apache.lucene.analysis.TokenStream;
import org.apache.lucene.analysis.standard.StandardAnalyzer;
import org.apache.lucene.analysis.tokenattributes.*;
import org.apache.lucene.codecs.KnnVectorsFormat;
import org.apache.lucene.codecs.lucene104.Lucene104Codec;
import org.apache.lucene.codecs.lucene104.Lucene104HnswScalarQuantizedVectorsFormat;
import org.apache.lucene.document.*;
import org.apache.lucene.index.*;
import org.apache.lucene.search.*;
import org.apache.lucene.store.*;
import org.apache.lucene.util.*;
import org.apache.lucene.util.quantization.QuantizedByteVectorValues.ScalarEncoding;

public class IndexCheck {
  static final int DOCUMENTS = 6000, VOCABULARY = 3000;
  static final PrintStream out = new PrintStream(System.out, true, StandardCharsets.UTF_8);

  public static void main(String[] args) throws Exception {
    switch (args[0]) {
      case "write" -> { for (String kind : new String[] {"plain", "sorted"}) write(Path.of(args[1], kind), kind.equals("sorted")); }
      case "read" -> { for (String kind : new String[] {"plain", "sorted"}) { out.println("=== " + kind); read(Path.of(args[1], kind)); } }
      case "analyze" -> analyze(Path.of(args[1]));
      default -> throw new IllegalArgumentException(args[0]);
    }
  }

  // ---- what both languages count alike

  static final class Dice {
    long x;
    Dice(long seed) { x = seed; }
    int next(int bound) { x = x * 6364136223846793005L + 1442695040888963407L; return (int) ((x >>> 33) % bound); }
    long big() { return ((long) next(1 << 30) << 32 | next(1 << 30)) * (next(2) == 0 ? 1 : -1); }
    byte[] bytes(int length) { byte[] b = new byte[length]; for (int i = 0; i < length; i++) b[i] = (byte) next(256); return b; }
  }

  static final class Sum {
    long h = 0xcbf29ce484222325L, n;
    void one(int b) { h = (h ^ (b & 255)) * 0x100000001b3L; }
    void add(int v) { for (int s = 0; s < 32; s += 8) one(v >>> s); n++; }
    void add(long v) { for (int s = 0; s < 64; s += 8) one((int) (v >>> s)); n++; }
    void add(byte[] b, int from, int length) { add(length); for (int i = from; i < from + length; i++) one(b[i]); }
    void add(BytesRef b) { if (b == null) add(-1); else add(b.bytes, b.offset, b.length); }
    void add(String s) { byte[] b = s.getBytes(StandardCharsets.UTF_8); add(b, 0, b.length); }
    @Override public String toString() { return n + " " + Long.toHexString(h); }
  }

  static String word(int n) {
    StringBuilder s = new StringBuilder();
    for (int x = n * 7 + 3; x > 0; x /= 13) s.append("abcdefghiklmn".charAt(x % 13));
    if (n % 11 == 0) s.append("\u00e9");
    if (n % 29 == 0) s.append("\u6f22\u5b57");
    if (n % 53 == 0) s.append("\ud83d\ude00");
    return s.toString();
  }

  // ---- writing

  static final class Words extends TokenStream {
    private final CharTermAttribute term = addAttribute(CharTermAttribute.class);
    private final PositionIncrementAttribute gap = addAttribute(PositionIncrementAttribute.class);
    private final OffsetAttribute offset = addAttribute(OffsetAttribute.class);
    private final PayloadAttribute payload = addAttribute(PayloadAttribute.class);
    private final String[] words;
    private int i, at;
    Words(String[] words) { this.words = words; }
    @Override public boolean incrementToken() {
      if (i == words.length) return false;
      clearAttributes();
      String w = words[i];
      term.append(w);
      offset.setOffset(at, at + w.length());
      at += w.length() + 1;
      gap.setPositionIncrement(i % 11 == 10 ? 3 : 1);
      if (i % 3 == 0) payload.setPayload(new BytesRef(new byte[] {(byte) i, (byte) w.length()}));
      i++;
      return true;
    }
    @Override public void reset() { i = at = 0; }
  }

  static FieldType type(IndexOptions options, boolean stored, boolean vectors, boolean tokenized) {
    FieldType t = new FieldType();
    t.setIndexOptions(options);
    t.setStored(stored);
    t.setTokenized(tokenized);
    t.setOmitNorms(tokenized == false);
    if (vectors) { t.setStoreTermVectors(true); t.setStoreTermVectorPositions(true); t.setStoreTermVectorOffsets(true); t.setStoreTermVectorPayloads(true); }
    t.freeze();
    return t;
  }

  static final FieldType FULL = type(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS, false, true, true), TITLE = type(IndexOptions.DOCS_AND_FREQS, true, false, true),
      BODY = type(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS, false, false, true), TAG = type(IndexOptions.DOCS, true, false, false);

  static Document document(int i, Dice d) {
    Document doc = new Document();
    doc.add(new StringField("id", Integer.toString(i), Field.Store.YES));
    String[] words = new String[1 + d.next(i % 97 == 0 ? 3000 : 40)];
    for (int k = 0; k < words.length; k++) words[k] = word((int) ((long) d.next(VOCABULARY) * d.next(VOCABULARY) / VOCABULARY));
    doc.add(new Field("text", new Words(words), FULL));
    doc.add(new Field("title", String.join(" ", Arrays.copyOf(words, Math.min(6, words.length))), TITLE));
    if (i % 3 != 0) doc.add(new Field("body", String.join(", ", words), BODY));
    doc.add(new Field("tag", word(d.next(20)), TAG));
    if (d.next(4) == 0) doc.add(new Field("tag", word(20 + d.next(200)), TAG));

    if (d.next(3) > 0) doc.add(new StoredField("s-int", d.next(1 << 30) - (1 << 29)));
    doc.add(new StoredField("s-long", d.next(2) == 0 ? d.big() : d.next(1 << 20) * 3_600_000L));
    doc.add(new StoredField("s-float", d.next(2) == 0 ? d.next(200) - 100 : d.next(1 << 24) / 1024f));
    doc.add(new StoredField("s-double", d.next(2) == 0 ? d.next(200) - 100 : d.next(1 << 30) / 4096d));
    doc.add(new StoredField("s-bytes", d.bytes(d.next(30))));

    doc.add(new NumericDocValuesField("n-all", d.big()));
    doc.add(new NumericDocValuesField("n-few", new long[] {-5, 1, 77, 1 << 20, 1L << 40}[d.next(5)]));
    doc.add(new NumericDocValuesField("n-gcd", 1000L * d.next(5000) - 7));
    doc.add(new NumericDocValuesField("n-same", 42));
    if (i % 7 == 0) doc.add(new NumericDocValuesField("n-sparse", d.next(1000)));
    doc.add(NumericDocValuesField.indexedField("n-skip", i / 10 + d.next(5)));
    doc.add(new BinaryDocValuesField("b-any", new BytesRef(d.bytes(d.next(20)))));
    doc.add(new BinaryDocValuesField("b-fixed", new BytesRef(d.bytes(8))));
    doc.add(new SortedDocValuesField("o-few", new BytesRef(word(d.next(12)))));
    if (d.next(5) > 0) doc.add(new SortedDocValuesField("o-many", new BytesRef(word(d.next(VOCABULARY)))));
    for (int k = d.next(5); k > 0; k--) doc.add(new SortedSetDocValuesField("set", new BytesRef(word(d.next(300)))));
    for (int k = d.next(4); k > 0; k--) doc.add(new SortedNumericDocValuesField("nums", d.next(100000) - 50000));

    doc.add(new IntPoint("p-int", d.next(2000) - 1000));
    doc.add(new LongPoint("p-long", d.big(), d.next(50)));
    if (i % 4 != 0) doc.add(new FloatPoint("p-float", d.next(1 << 20) / 256f));
    doc.add(new DoublePoint("p-double", d.next(100), d.next(1 << 28) / 1024d, -d.next(9)));

    if (i % 5 != 0) doc.add(new KnnByteVectorField("v-byte", d.bytes(24), VectorSimilarityFunction.EUCLIDEAN));
    doc.add(new KnnFloatVectorField("v-float", floats(d, 16), VectorSimilarityFunction.EUCLIDEAN));
    if (i % 2 == 0) doc.add(new KnnFloatVectorField("v-8", floats(d, 40), VectorSimilarityFunction.EUCLIDEAN));
    if (i % 2 == 0) doc.add(new KnnFloatVectorField("v-4", floats(d, 41), VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT));
    if (i % 2 == 0) doc.add(new KnnFloatVectorField("v-1", floats(d, 64), VectorSimilarityFunction.COSINE));
    return doc;
  }

  static float[] floats(Dice d, int length) { float[] v = new float[length]; for (int i = 0; i < length; i++) v[i] = (d.next(256) - 128) / 64f + (i % 3 == 0 ? 0.5f : 0); return v; }

  static IndexWriter writer(Directory dir, boolean sorted) throws IOException {
    IndexWriterConfig c = new IndexWriterConfig(new StandardAnalyzer());
    c.setMaxBufferedDocs(512);
    c.setRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH);
    LogDocMergePolicy merges = new LogDocMergePolicy();
    merges.setMergeFactor(5);
    c.setMergePolicy(merges);
    c.setUseCompoundFile(sorted);
    c.setMergeScheduler(new SerialMergeScheduler());
    if (sorted) c.setIndexSort(new Sort(new SortField("n-few", SortField.Type.LONG), new SortField("o-few", SortField.Type.STRING, true), new SortField("n-skip", SortField.Type.LONG)));
    c.setCodec(new Lucene104Codec(sorted ? Lucene104Codec.Mode.BEST_COMPRESSION : Lucene104Codec.Mode.BEST_SPEED) {
      @Override public KnnVectorsFormat getKnnVectorsFormatForField(String field) {
        return switch (field) {
          case "v-8" -> new Lucene104HnswScalarQuantizedVectorsFormat(ScalarEncoding.UNSIGNED_BYTE, 16, 100);
          case "v-4" -> new Lucene104HnswScalarQuantizedVectorsFormat(ScalarEncoding.PACKED_NIBBLE, 16, 100);
          case "v-1" -> new Lucene104HnswScalarQuantizedVectorsFormat(ScalarEncoding.SINGLE_BIT_QUERY_NIBBLE, 16, 100);
          default -> super.getKnnVectorsFormatForField(field);
        };
      }
    });
    c.getCodec().compoundFormat().setShouldUseCompoundFile(sorted);
    return new IndexWriter(dir, c);
  }

  static void write(Path path, boolean sorted) throws IOException {
    Dice d = new Dice(sorted ? 11 : 7);
    try (Directory dir = FSDirectory.open(path); IndexWriter w = writer(dir, sorted)) {
      for (int i = 0; i < DOCUMENTS; i++) {
        w.addDocument(document(i, d));
        if (i == DOCUMENTS * 2 / 3) w.commit();
      }
      for (int i = 0; i < DOCUMENTS; i += 17) w.deleteDocuments(new Term("id", Integer.toString(i)));
      w.commit();
      for (int i = 5; i < DOCUMENTS; i += 23) w.updateNumericDocValue(new Term("id", Integer.toString(i)), "n-all", i * 3L);
      for (int i = 6; i < DOCUMENTS; i += 29) w.updateBinaryDocValue(new Term("id", Integer.toString(i)), "b-any", new BytesRef(word(i)));
      w.commit();
      if (sorted) w.forceMerge(1);
    }
  }

  // ---- reading

  static void read(Path path) throws IOException {
    try (Directory dir = FSDirectory.open(path); DirectoryReader reader = DirectoryReader.open(dir)) {
      try (CheckIndex check = new CheckIndex(dir)) { out.println("clean " + check.checkIndex().clean); }
      for (LeafReaderContext leaf : reader.leaves()) dump(leaf.reader());
      ask(reader);
    }
  }

  static void dump(LeafReader r) throws IOException {
    out.println("--- segment: " + r.maxDoc() + " documents, " + r.numDocs() + " alive, sorted by " + r.getMetaData().sort());
    Bits live = r.getLiveDocs();
    Sum alive = new Sum();
    if (live != null) for (int i = 0; i < live.length(); i++) alive.add(live.get(i) ? 1 : 0);
    out.println("alive " + alive);
    List<FieldInfo> infos = new ArrayList<>();
    for (FieldInfo f : r.getFieldInfos()) infos.add(f);
    for (FieldInfo f : infos) {
      out.println("field " + f.number + " " + f.name + " " + f.getIndexOptions() + " " + f.getDocValuesType() + " " + f.docValuesSkipIndexType() + " " + f.getPointDimensionCount() + "/" + f.getPointIndexDimensionCount() + "/" + f.getPointNumBytes()
          + " " + f.getVectorDimension() + " " + f.getVectorEncoding() + " " + f.getVectorSimilarityFunction() + " " + f.omitsNorms() + " " + f.hasPayloads() + " " + f.hasTermVectors() + " " + f.getDocValuesGen());
      postings(r, f);
      docValues(r, f);
      points(r, f);
      vectors(r, f);
    }
    Sum stored = new Sum();
    StoredFields fields = r.storedFields();
    for (int doc = 0; doc < r.maxDoc(); doc++) {
      for (IndexableField f : fields.document(doc)) {
        stored.add(f.name());
        Number number = f.numericValue();
        if (number instanceof Integer x) stored.add(x.intValue());
        else if (number instanceof Long x) stored.add(x.longValue());
        else if (number instanceof Float x) stored.add(Float.floatToRawIntBits(x));
        else if (number instanceof Double x) stored.add(Double.doubleToRawLongBits(x));
        else if (f.binaryValue() != null) stored.add(f.binaryValue());
        else stored.add(f.stringValue());
      }
    }
    out.println("stored " + stored);
    Sum vectors = new Sum();
    TermVectors all = r.termVectors();
    for (int doc = 0; doc < r.maxDoc(); doc++) {
      Fields one = all.get(doc);
      if (one == null) { vectors.add(-1); continue; }
      for (String name : one) { vectors.add(name); terms(one.terms(name), vectors); }
    }
    out.println("term vectors " + vectors);
  }

  static void terms(Terms terms, Sum sum) throws IOException {
    TermsEnum t = terms.iterator();
    PostingsEnum p = null;
    for (BytesRef term = t.next(); term != null; term = t.next()) {
      sum.add(term);
      sum.add(t.docFreq());
      sum.add(t.totalTermFreq());
      p = t.postings(p, PostingsEnum.ALL);
      for (int doc = p.nextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = p.nextDoc()) {
        sum.add(doc);
        int freq = p.freq();
        sum.add(freq);
        if (terms.hasPositions()) for (int i = 0; i < freq; i++) { sum.add(p.nextPosition()); sum.add(p.startOffset()); sum.add(p.endOffset()); sum.add(p.getPayload()); }
      }
    }
  }

  static void postings(LeafReader r, FieldInfo f) throws IOException {
    Terms terms = r.terms(f.name);
    if (terms == null) return;
    Sum sum = new Sum();
    terms(terms, sum);
    out.println("  terms " + terms.size() + " " + terms.getSumTotalTermFreq() + " " + terms.getSumDocFreq() + " " + terms.getDocCount() + " " + terms.getMin().utf8ToString() + " " + terms.getMax().utf8ToString() + ": " + sum);
    Sum seeks = new Sum();
    TermsEnum t = terms.iterator();
    Dice d = new Dice(3);
    PostingsEnum p = null;
    for (int i = 0; i < 300; i++) {
      TermsEnum.SeekStatus status = t.seekCeil(new BytesRef(word(d.next(VOCABULARY * 2))));
      seeks.add(status == TermsEnum.SeekStatus.END ? 2 : status == TermsEnum.SeekStatus.FOUND ? 1 : 0);
      if (status == TermsEnum.SeekStatus.END) continue;
      seeks.add(t.term());
      p = t.postings(p, PostingsEnum.FREQS);
      for (int doc = p.advance(d.next(r.maxDoc())); doc != DocIdSetIterator.NO_MORE_DOCS; doc = doc + 40 < r.maxDoc() ? p.advance(doc + 40) : DocIdSetIterator.NO_MORE_DOCS) { seeks.add(doc); seeks.add(p.freq()); }
    }
    out.println("  seeks " + seeks);
    NumericDocValues norms = r.getNormValues(f.name);
    if (norms != null) { Sum n = new Sum(); numbers(norms, n); out.println("  norms " + n); }
  }

  static void numbers(NumericDocValues v, Sum sum) throws IOException { for (int doc = v.nextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = v.nextDoc()) { sum.add(doc); sum.add(v.longValue()); } }

  static void docValues(LeafReader r, FieldInfo f) throws IOException {
    Sum sum = new Sum();
    switch (f.getDocValuesType()) {
      case NONE -> { return; }
      case NUMERIC -> numbers(r.getNumericDocValues(f.name), sum);
      case BINARY -> { BinaryDocValues v = r.getBinaryDocValues(f.name); for (int doc = v.nextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = v.nextDoc()) { sum.add(doc); sum.add(v.binaryValue()); } }
      case SORTED -> { SortedDocValues v = r.getSortedDocValues(f.name); for (int doc = v.nextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = v.nextDoc()) { sum.add(doc); sum.add(v.ordValue()); } for (int i = 0; i < v.getValueCount(); i++) sum.add(v.lookupOrd(i)); }
      case SORTED_NUMERIC -> { SortedNumericDocValues v = r.getSortedNumericDocValues(f.name); for (int doc = v.nextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = v.nextDoc()) { sum.add(doc); for (int i = v.docValueCount(); i > 0; i--) sum.add(v.nextValue()); } }
      case SORTED_SET -> { SortedSetDocValues v = r.getSortedSetDocValues(f.name); for (int doc = v.nextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = v.nextDoc()) { sum.add(doc); for (int i = v.docValueCount(); i > 0; i--) sum.add(v.nextOrd()); } for (long i = 0; i < v.getValueCount(); i++) sum.add(v.lookupOrd(i)); }
    }
    out.println("  doc values " + sum);
    DocValuesSkipper s = r.getDocValuesSkipper(f.name);
    if (s == null) return;
    Sum skips = new Sum();
    skips.add(s.minValue()); skips.add(s.maxValue()); skips.add(s.docCount());
    for (s.advance(0); s.minDocID(0) != DocIdSetIterator.NO_MORE_DOCS; s.advance(s.maxDocID(0) + 1)) for (int l = 0; l < s.numLevels(); l++) { skips.add(s.minDocID(l)); skips.add(s.maxDocID(l)); skips.add(s.minValue(l)); skips.add(s.maxValue(l)); skips.add(s.docCount(l)); }
    out.println("  skips " + skips);
  }

  static void points(LeafReader r, FieldInfo f) throws IOException {
    PointValues v = r.getPointValues(f.name);
    if (v == null) return;
    Sum sum = new Sum();
    sum.add(v.getMinPackedValue(), 0, v.getMinPackedValue().length);
    sum.add(v.getMaxPackedValue(), 0, v.getMaxPackedValue().length);
    v.intersect(new PointValues.IntersectVisitor() {
      @Override public void visit(int doc) { throw new IllegalStateException(); }
      @Override public void visit(int doc, byte[] value) { sum.add(doc); sum.add(value, 0, value.length); }
      @Override public PointValues.Relation compare(byte[] min, byte[] max) { sum.add(min, 0, min.length); sum.add(max, 0, max.length); return PointValues.Relation.CELL_CROSSES_QUERY; }
    });
    out.println("  points " + v.size() + " " + v.getDocCount() + ": " + sum);
  }

  static void vectors(LeafReader r, FieldInfo f) throws IOException {
    if (f.getVectorDimension() == 0) return;
    Sum sum = new Sum();
    KnnVectorValues.DocIndexIterator it;
    if (f.getVectorEncoding() == VectorEncoding.BYTE) {
      ByteVectorValues v = r.getByteVectorValues(f.name);
      it = v.iterator();
      for (int doc = it.nextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = it.nextDoc()) { sum.add(doc); byte[] b = v.vectorValue(it.index()); sum.add(b, 0, b.length); }
    } else {
      FloatVectorValues v = r.getFloatVectorValues(f.name);
      it = v.iterator();
      for (int doc = it.nextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = it.nextDoc()) { sum.add(doc); for (float x : v.vectorValue(it.index())) sum.add(Float.floatToRawIntBits(x)); }
    }
    out.println("  vectors " + sum);
  }

  static void ask(DirectoryReader reader) throws IOException {
    IndexSearcher s = new IndexSearcher(reader);
    s.setQueryCache(null);
    String a = word(1), b = word(4), c = word(33), rare = word(2000);
    Dice d = new Dice(99);
    float[] near16 = floats(d, 16), near40 = floats(d, 40), near41 = floats(d, 41), near64 = floats(d, 64);
    byte[] nearBytes = d.bytes(24);
    Query[] queries = {
      new TermQuery(new Term("text", a)), new TermQuery(new Term("title", b)), new TermQuery(new Term("text", rare)),
      new BooleanQuery.Builder().add(new TermQuery(new Term("text", a)), BooleanClause.Occur.MUST).add(new TermQuery(new Term("text", b)), BooleanClause.Occur.MUST).add(new TermQuery(new Term("title", c)), BooleanClause.Occur.SHOULD).build(),
      new BooleanQuery.Builder().add(new TermQuery(new Term("text", a)), BooleanClause.Occur.SHOULD).add(new TermQuery(new Term("text", b)), BooleanClause.Occur.SHOULD).add(new TermQuery(new Term("body", c)), BooleanClause.Occur.SHOULD).setMinimumNumberShouldMatch(2).build(),
      new BooleanQuery.Builder().add(new TermQuery(new Term("text", a)), BooleanClause.Occur.MUST).add(new TermQuery(new Term("tag", word(3))), BooleanClause.Occur.MUST_NOT).add(IntPoint.newRangeQuery("p-int", -200, 300), BooleanClause.Occur.FILTER).build(),
      new PhraseQuery("text", a, b), new PhraseQuery(4, "text", a, b), new PhraseQuery("body", word(2), word(5)),
      new PrefixQuery(new Term("text", "da")), new WildcardQuery(new Term("text", "?b*")), new FuzzyQuery(new Term("text", word(300)), 1), new RegexpQuery(new Term("text", "[a-c]+d.*")),
      new DisjunctionMaxQuery(List.of(new TermQuery(new Term("text", a)), new TermQuery(new Term("title", a))), 0.1f), new BoostQuery(new TermQuery(new Term("text", c)), 2.5f),
      new SynonymQuery.Builder("text").addTerm(new Term("text", a)).addTerm(new Term("text", c), 0.5f).build(),
      new TermInSetQuery("tag", List.of(new BytesRef(word(1)), new BytesRef(word(25)), new BytesRef(word(99)))), new ConstantScoreQuery(new TermQuery(new Term("text", b))),
      LongPoint.newRangeQuery("p-long", new long[] {Long.MIN_VALUE / 2, 3}, new long[] {Long.MAX_VALUE / 3, 20}), DoublePoint.newRangeQuery("p-double", new double[] {10, 0, -5}, new double[] {60, 1e5, 0}), FloatPoint.newRangeQuery("p-float", 100f, 900f),
      NumericDocValuesField.newSlowRangeQuery("n-skip", 100, 180), SortedNumericDocValuesField.newSlowRangeQuery("nums", -100, 900), SortedSetDocValuesField.newSlowRangeQuery("set", new BytesRef("b"), new BytesRef("d"), true, false),
      new FieldExistsQuery("n-sparse"), new FieldExistsQuery("text"), MatchAllDocsQuery.INSTANCE,
      new KnnByteVectorQuery("v-byte", nearBytes, 20), new KnnByteVectorQuery("v-byte", nearBytes, 20, new TermQuery(new Term("text", a))), new KnnFloatVectorQuery("v-float", near16, 20),
      new KnnFloatVectorQuery("v-8", near40, 20), new KnnFloatVectorQuery("v-4", near41, 20), new KnnFloatVectorQuery("v-1", near64, 20),
    };
    Sort[] sorts = {new Sort(new SortField("n-gcd", SortField.Type.LONG, true), SortField.FIELD_DOC), new Sort(new SortField("o-few", SortField.Type.STRING), new SortField("n-all", SortField.Type.LONG)), new Sort(new SortedNumericSortField("nums", SortField.Type.LONG), SortField.FIELD_SCORE, SortField.FIELD_DOC)};
    for (int i = 0; i < queries.length; i++) {
      Query q = queries[i];
      StringBuilder line = new StringBuilder("query ").append(i).append(' ').append(s.count(q)).append(':');
      TopDocs top = s.search(q, 15);
      for (ScoreDoc hit : top.scoreDocs) line.append(' ').append(hit.doc).append('/').append(Integer.toHexString(Float.floatToRawIntBits(hit.score)));
      for (Sort sort : sorts) { line.append(" |"); for (ScoreDoc hit : s.search(q, 8, sort).scoreDocs) line.append(' ').append(hit.doc); }
      out.println(line);
    }
    Explanation e = s.explain(queries[3], s.search(queries[3], 1).scoreDocs[0].doc);
    out.println(e.toString().strip());
  }

  // ---- analysis: a file of texts, a line each

  static void analyze(Path file) throws IOException {
    Analyzer analyzer = new StandardAnalyzer();
    Sum all = new Sum();
    try (BufferedReader lines = Files.newBufferedReader(file, StandardCharsets.UTF_8)) {
      for (String line = lines.readLine(); line != null; line = lines.readLine()) {
        try (TokenStream t = analyzer.tokenStream("f", new StringReader(line))) {
          CharTermAttribute term = t.addAttribute(CharTermAttribute.class); OffsetAttribute offset = t.addAttribute(OffsetAttribute.class); PositionIncrementAttribute gap = t.addAttribute(PositionIncrementAttribute.class); TypeAttribute type = t.addAttribute(TypeAttribute.class);
          t.reset();
          while (t.incrementToken()) { all.add(term.toString()); all.add(offset.startOffset()); all.add(offset.endOffset()); all.add(gap.getPositionIncrement()); all.add(type.type()); }
          t.end();
          all.add(offset.endOffset());
        }
      }
    }
    out.println("tokens " + all);
  }
}
