// The Java side of index-check.cs: the same documents, the same questions, the same lines of output. What one of the two does, the other does
// at the same place.

import java.io.BufferedReader;
import java.io.IOException;
import java.io.PrintStream;
import java.io.StringReader;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.text.BreakIterator;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Collection;
import java.util.HashSet;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import java.util.Set;
import java.util.TreeMap;
import org.apache.lucene.analysis.*;
import org.apache.lucene.analysis.core.WhitespaceTokenizer;
import org.apache.lucene.analysis.standard.StandardAnalyzer;
import org.apache.lucene.analysis.tokenattributes.*;
import org.apache.lucene.codecs.KnnVectorsFormat;
import org.apache.lucene.codecs.PostingsFormat;
import org.apache.lucene.codecs.lucene104.Lucene104Codec;
import org.apache.lucene.codecs.lucene104.Lucene104HnswScalarQuantizedVectorsFormat;
import org.apache.lucene.document.*;
import org.apache.lucene.facet.*;
import org.apache.lucene.facet.range.DoubleRangeFacetCounts;
import org.apache.lucene.facet.range.LongRangeFacetCounts;
import org.apache.lucene.facet.sortedset.*;
import org.apache.lucene.facet.taxonomy.*;
import org.apache.lucene.facet.taxonomy.directory.*;
import org.apache.lucene.index.*;
import org.apache.lucene.index.memory.MemoryIndex;
import org.apache.lucene.search.*;
import org.apache.lucene.search.grouping.BlockGroupingCollectorManager;
import org.apache.lucene.search.grouping.GroupDocs;
import org.apache.lucene.search.grouping.GroupedFacetResult;
import org.apache.lucene.search.grouping.GroupingSearch;
import org.apache.lucene.search.grouping.TermGroupFacetCollectorManager;
import org.apache.lucene.search.grouping.TopGroups;
import org.apache.lucene.search.highlight.Highlighter;
import org.apache.lucene.search.highlight.QueryScorer;
import org.apache.lucene.search.highlight.SimpleFragmenter;
import org.apache.lucene.search.highlight.SimpleHTMLFormatter;
import org.apache.lucene.search.join.BitSetProducer;
import org.apache.lucene.search.join.CheckJoinIndex;
import org.apache.lucene.search.join.JoinUtil;
import org.apache.lucene.search.join.ParentChildrenBlockJoinQuery;
import org.apache.lucene.search.join.QueryBitSetProducer;
import org.apache.lucene.search.join.ToChildBlockJoinQuery;
import org.apache.lucene.search.join.ToParentBlockJoinQuery;
import org.apache.lucene.search.join.ToParentBlockJoinSortField;
import org.apache.lucene.search.highlight.QueryScorer;
import org.apache.lucene.search.highlight.SimpleFragmenter;
import org.apache.lucene.search.highlight.SimpleHTMLFormatter;
import org.apache.lucene.search.matchhighlight.FieldValueHighlighters;
import org.apache.lucene.search.matchhighlight.MatchHighlighter;
import org.apache.lucene.search.suggest.BitsProducer;
import org.apache.lucene.search.suggest.InputIterator;
import org.apache.lucene.search.suggest.Lookup;
import org.apache.lucene.search.suggest.analyzing.AnalyzingInfixSuggester;
import org.apache.lucene.search.suggest.analyzing.AnalyzingSuggester;
import org.apache.lucene.search.suggest.document.Completion104PostingsFormat;
import org.apache.lucene.search.suggest.document.CompletionAnalyzer;
import org.apache.lucene.search.suggest.document.CompletionQuery;
import org.apache.lucene.search.suggest.document.CompletionTerms;
import org.apache.lucene.search.suggest.document.ContextQuery;
import org.apache.lucene.search.suggest.document.ContextSuggestField;
import org.apache.lucene.search.suggest.document.FuzzyCompletionQuery;
import org.apache.lucene.search.suggest.document.PrefixCompletionQuery;
import org.apache.lucene.search.suggest.document.RegexCompletionQuery;
import org.apache.lucene.search.suggest.document.SuggestField;
import org.apache.lucene.search.suggest.document.SuggestIndexSearcher;
import org.apache.lucene.search.suggest.document.TopSuggestDocs;
import org.apache.lucene.search.uhighlight.UnifiedHighlighter;
import org.apache.lucene.search.vectorhighlight.BreakIteratorBoundaryScanner;
import org.apache.lucene.search.vectorhighlight.FastVectorHighlighter;
import org.apache.lucene.search.vectorhighlight.FieldQuery;
import org.apache.lucene.search.vectorhighlight.SimpleFragListBuilder;
import org.apache.lucene.search.vectorhighlight.SimpleFragmentsBuilder;
import org.apache.lucene.store.*;
import org.apache.lucene.util.*;
import org.apache.lucene.util.packed.PackedInts;
import org.apache.lucene.util.quantization.QuantizedByteVectorValues.ScalarEncoding;

public class IndexCheck {
  static final int DOCUMENTS = 6000, VOCABULARY = 3000;
  static final PrintStream out = new PrintStream(System.out, true, StandardCharsets.UTF_8);

  public static void main(String[] args) throws Exception {
    switch (args[0]) {
      case "write" -> { for (String kind : new String[] {"plain", "sorted"}) write(Path.of(args[1], kind), kind.equals("sorted")); writeFacets(Path.of(args[1], "facets")); writeHighlight(Path.of(args[1], "highlight")); writeJoin(Path.of(args[1], "join")); writeSuggest(Path.of(args[1], "suggest")); }
      case "read" -> { for (String kind : new String[] {"plain", "sorted"}) { out.println("=== " + kind); read(Path.of(args[1], kind)); } out.println("=== facets"); readFacets(Path.of(args[1], "facets")); out.println("=== highlight"); readHighlight(Path.of(args[1], "highlight")); out.println("=== join"); readJoin(Path.of(args[1], "join")); out.println("=== suggest"); readSuggest(Path.of(args[1], "suggest")); }
      case "parse" -> parse();
      case "tokens" -> tokens(Path.of(args[1]));
      case "analyze" -> analyze(Path.of(args[1]));
      default -> throw new IllegalArgumentException(args[0]);
    }
  }

  // ---- what the query parsers make of a text

  static final String[] PIECES = {
        "shoes", "running", "a", "title", "price", "10", "2.5", "2,", "2024-01-05", "AND", "OR", "NOT", "TO", "&&", "||", "!", "+", "-", "(", ")", "(", ")", ":", ":", ":", "\"", "\"", "~", "~2", "~0.5", "^", "^2",
        "^x", "[", "]", "{", "}", "*", "?", "boot*", "b?t", "\\", "\\+", "\\", "/", "/ab.*/", "<", "<=", ">", ">=", "=", "@", "@2", "fn:ordered(", "fn:", "w", "3w", "2n", ",", "or(", "and(", " ", " ", " ", " ", " ", " ", "\t", "\u00e9",
        "\u65e5\u672c", "'", "."
  };

  static final String[] CLAUSES = {
        "title:shoes", "+price:[10 TO 50]", "\"running shoes\"~2", "(a OR title:b*)^2", "-x", "price:{* TO 5}", "f:(a b)", "wo~", "word", "\"word\"", "\"wor\"*", "day:[2024-01-05 TO 2024-02-01]", "a 3w \"b c\"", "and(a, b*)"
  };

  static void parse() {
    Dice dice = new Dice(5); StandardAnalyzer analyzer = new StandardAnalyzer();
    for (int i = 0; i < 4000; i++) {
      StringBuilder made = new StringBuilder();
      for (int k = 1 + dice.next(dice.next(2) == 0 ? 4 : 9); k > 0; k--) {
        made.append(dice.next(2) == 0 ? PIECES[dice.next(PIECES.length)] : CLAUSES[dice.next(CLAUSES.length)]);
        if (dice.next(3) > 0) made.append(' ');
      }

      String text = made.toString();
      outcome("classic", text, () -> { var p = new org.apache.lucene.queryparser.classic.QueryParser("text", analyzer); p.setLocale(Locale.ROOT); return p.parse(text); });
      outcome("flexible", text, () -> { var p = new org.apache.lucene.queryparser.flexible.standard.StandardQueryParser(analyzer); p.setLocale(Locale.ROOT); return p.parse(text, "text"); });
      outcome("complex", text, () -> { var p = new org.apache.lucene.queryparser.complexPhrase.ComplexPhraseQueryParser("text", analyzer); p.setLocale(Locale.ROOT); return p.parse(text); });
      outcome("surround", text, () -> org.apache.lucene.queryparser.surround.parser.QueryParser.parse(text));
    }
  }

  static void outcome(String parser, String text, java.util.concurrent.Callable<Object> parse) {
    String outcome;
    try { outcome = parse.call().toString(); } catch (Throwable e) { outcome = e.getClass().getSimpleName().endsWith("ParseException") ? "! " + e.getMessage() : "another exception"; }
    out.println((parser + " [" + text + "] " + outcome).replace("\r", "").replace("\n", "\\n"));
  }

  // ---- what every analyzer, tokenizer and filter makes of the same texts

  static void tokens(Path folder) throws Exception {
    Locale.setDefault(Locale.ROOT);
    List<String> texts = List.of(Files.readString(folder.resolve("texts.txt"), StandardCharsets.UTF_8).split("\n"));
    for (String line : Files.readAllLines(folder.resolve("names.txt"))) {
      Analyzer analyzer;
      try { analyzer = make(line.split(" ")); } catch (Throwable e) { out.println(line + ": cannot be made"); continue; }
      for (int i = 0; i < texts.size(); i++) out.println(line + ": " + i + tokens(analyzer, texts.get(i)));
    }
  }

  static <T> T informed(T factory) throws IOException { if (factory instanceof ResourceLoaderAware aware) aware.inform(new ClasspathResourceLoader(IndexCheck.class)); return factory; }

  static Analyzer make(String[] parts) throws Exception {
    Map<String, String> settings = new java.util.HashMap<>();
    for (int i = 2; i < parts.length; i++) { int at = parts[i].indexOf('='); settings.put(parts[i].substring(0, at), parts[i].substring(at + 1)); }
    switch (parts[0]) {
      case "analyzer": return (Analyzer) Class.forName("org.apache.lucene.analysis." + parts[1]).getConstructor().newInstance();
      case "tokenizer": TokenizerFactory tokenizer = informed(TokenizerFactory.forName(parts[1], settings)); return new Chain(null, () -> new Analyzer.TokenStreamComponents(tokenizer.create()));
      case "filter": TokenFilterFactory filter = informed(TokenFilterFactory.forName(parts[1], settings)); return new Chain(null, () -> { Tokenizer source = new WhitespaceTokenizer(); return new Analyzer.TokenStreamComponents(source, filter.create(source)); });
      default: CharFilterFactory chars = informed(CharFilterFactory.forName(parts[1], settings)); return new Chain(chars, () -> new Analyzer.TokenStreamComponents(new WhitespaceTokenizer()));
    }
  }

  static String tokens(Analyzer analyzer, String text) {
    StringBuilder s = new StringBuilder();
    try (TokenStream stream = analyzer.tokenStream("f", new StringReader(text))) {
      CharTermAttribute term = stream.addAttribute(CharTermAttribute.class); OffsetAttribute offset = stream.addAttribute(OffsetAttribute.class); PositionIncrementAttribute gap = stream.addAttribute(PositionIncrementAttribute.class);
      PositionLengthAttribute length = stream.addAttribute(PositionLengthAttribute.class); TypeAttribute type = stream.addAttribute(TypeAttribute.class); FlagsAttribute flags = stream.addAttribute(FlagsAttribute.class);
      PayloadAttribute payload = stream.addAttribute(PayloadAttribute.class); stream.reset();
      while (stream.incrementToken()) s.append(" " + term + "/" + offset.startOffset() + "-" + offset.endOffset() + "/" + gap.getPositionIncrement() + "/" + length.getPositionLength() + "/" + type.type() + "/" + flags.getFlags() + "/" + (payload.getPayload() == null ? "" : payload.getPayload()));
      stream.end(); s.append(" end " + offset.endOffset() + "/" + gap.getPositionIncrement());
    } catch (Exception e) { s.append(" an exception"); }
    StringBuilder escaped = new StringBuilder();
    for (char c : s.toString().toCharArray()) escaped.append(c < ' ' || c > '~' ? String.format("\\u%04x", (int) c) : c);
    return escaped.toString();
  }

  static final class Chain extends Analyzer {
    final CharFilterFactory chars; final java.util.function.Supplier<TokenStreamComponents> make;
    Chain(CharFilterFactory chars, java.util.function.Supplier<TokenStreamComponents> make) { this.chars = chars; this.make = make; }
    @Override protected java.io.Reader initReader(String field, java.io.Reader reader) { return chars == null ? reader : chars.create(reader); }
    @Override protected TokenStreamComponents createComponents(String field) { return make.get(); }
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

  // ---- facets

  static FacetsConfig facetsConfig() {
    FacetsConfig config = new FacetsConfig();
    config.setHierarchical("cat", true);
    config.setMultiValued("cat", true);
    config.setRequireDimCount("cat", true);
    config.setHierarchical("ssdv_cat", true);
    config.setMultiValued("ssdv_cat", true);
    config.setIndexFieldName("ssdv_cat", "$facets.ssdv");
    config.setIndexFieldName("ssdv_brand", "$facets.ssdv");
    config.setMultiValued("int_assoc", true);
    config.setIndexFieldName("int_assoc", "$facets.int");
    config.setMultiValued("float_assoc", true);
    config.setIndexFieldName("float_assoc", "$facets.float");
    return config;
  }

  static void writeFacets(Path path) throws IOException {
    FacetsConfig config = facetsConfig();
    Dice d = new Dice(13);
    try (Directory indexDir = FSDirectory.open(path.resolve("index"));
        Directory taxoDir = FSDirectory.open(path.resolve("taxo"));
        IndexWriter w = writer(indexDir, false);
        DirectoryTaxonomyWriter tw = new DirectoryTaxonomyWriter(taxoDir, IndexWriterConfig.OpenMode.CREATE)) {
      for (int i = 0; i < 2000; i++) {
        Document doc = new Document();
        doc.add(new StringField("id", Integer.toString(i), Field.Store.YES));
        String[] words = new String[1 + d.next(12)];
        for (int k = 0; k < words.length; k++) words[k] = word(d.next(200));
        doc.add(new TextField("text", String.join(" ", words), Field.Store.NO));
        String brand = "b" + d.next(15), c1 = "c" + d.next(5), c2 = "s" + d.next(10);
        doc.add(new FacetField("brand", brand));
        doc.add(new FacetField("cat", c1, c2));
        if (d.next(3) == 0) doc.add(new FacetField("cat", "c" + d.next(5), "s" + d.next(10)));
        doc.add(new SortedSetDocValuesFacetField("ssdv_brand", brand));
        doc.add(new SortedSetDocValuesFacetField("ssdv_cat", c1, c2));
        if (d.next(3) == 0) doc.add(new SortedSetDocValuesFacetField("ssdv_cat", "c" + d.next(5), "s" + d.next(10)));
        doc.add(new NumericDocValuesField("price", d.next(10000)));
        doc.add(new DoubleDocValuesField("rating", d.next(100) / 4.0));
        doc.add(new IntAssociationFacetField(1 + d.next(10), "int_assoc", "a" + d.next(8)));
        if (d.next(2) == 0) doc.add(new IntAssociationFacetField(1 + d.next(10), "int_assoc", "a" + d.next(8)));
        doc.add(new FloatAssociationFacetField((1 + d.next(40)) / 4f, "float_assoc", "f" + d.next(8)));
        if (d.next(2) == 0) doc.add(new FloatAssociationFacetField((1 + d.next(40)) / 4f, "float_assoc", "f" + d.next(8)));
        w.addDocument(config.build(tw, doc));
        if (i == 1000) { tw.commit(); w.commit(); }
      }
      for (int i = 0; i < 2000; i += 17) w.deleteDocuments(new Term("id", Integer.toString(i)));
      tw.commit();
      w.commit();
    }
  }

  static void printFacet(String tag, FacetResult result) {
    out.println(tag + " " + (result == null ? "null" : result.toString().stripTrailing()));
  }

  static void readFacets(Path path) throws IOException {
    FacetsConfig config = facetsConfig();
    try (Directory indexDir = FSDirectory.open(path.resolve("index"));
        Directory taxoDir = FSDirectory.open(path.resolve("taxo"))) {
      try (CheckIndex check = new CheckIndex(indexDir)) { out.println("clean-index " + check.checkIndex().clean); }
      try (CheckIndex check = new CheckIndex(taxoDir)) { out.println("clean-taxo " + check.checkIndex().clean); }
      try (DirectoryReader reader = DirectoryReader.open(indexDir);
          DirectoryTaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoDir)) {
        out.println("facets docs=" + reader.numDocs() + " taxo=" + taxoReader.getSize());
        IndexSearcher searcher = new IndexSearcher(reader);
        searcher.setQueryCache(null);
        Query q = new TermQuery(new Term("text", word(1)));

        FacetsCollector fcAll = searcher.search(MatchAllDocsQuery.INSTANCE, new FacetsCollectorManager());
        Facets taxoAll = new FastTaxonomyFacetCounts(taxoReader, config, fcAll);
        printFacet("taxo-all-brand", taxoAll.getTopChildren(10, "brand"));
        printFacet("taxo-all-cat", taxoAll.getTopChildren(10, "cat"));
        printFacet("taxo-all-cat-c0", taxoAll.getTopChildren(10, "cat", "c0"));
        out.println("taxo-all-specific " + taxoAll.getSpecificValue("cat", "c0"));

        FacetsCollector fcQ = searcher.search(q, new FacetsCollectorManager());
        Facets taxoQ = new FastTaxonomyFacetCounts(taxoReader, config, fcQ);
        printFacet("taxo-q-brand", taxoQ.getTopChildren(10, "brand"));
        printFacet("taxo-q-cat", taxoQ.getTopChildren(10, "cat"));
        for (FacetResult dim : taxoQ.getAllDims(10)) printFacet("taxo-q-dim", dim);

        SortedSetDocValuesReaderState ssdvState = new DefaultSortedSetDocValuesReaderState(reader, "$facets.ssdv", config);
        Facets ssdvAll = new SortedSetDocValuesFacetCounts(ssdvState);
        printFacet("ssdv-all-brand", ssdvAll.getTopChildren(10, "ssdv_brand"));
        printFacet("ssdv-all-cat", ssdvAll.getTopChildren(10, "ssdv_cat"));
        printFacet("ssdv-all-cat-c0", ssdvAll.getTopChildren(10, "ssdv_cat", "c0"));

        Facets ssdvQ = new SortedSetDocValuesFacetCounts(ssdvState, fcQ);
        printFacet("ssdv-q-brand", ssdvQ.getTopChildren(10, "ssdv_brand"));
        printFacet("ssdv-q-cat", ssdvQ.getTopChildren(10, "ssdv_cat"));
        for (FacetResult dim : ssdvQ.getAllDims(10)) printFacet("ssdv-q-dim", dim);

        Facets longRanges = new LongRangeFacetCounts("price", fcQ,
            new org.apache.lucene.facet.range.LongRange("<1000", 0, true, 1000, false),
            new org.apache.lucene.facet.range.LongRange("1000-5000", 1000, true, 5000, true),
            new org.apache.lucene.facet.range.LongRange("3000-8000", 3000, true, 8000, false),
            new org.apache.lucene.facet.range.LongRange(">=5000", 5000, true, 10000, true));
        printFacet("range-long", longRanges.getTopChildren(10, "price"));

        Facets doubleRanges = new DoubleRangeFacetCounts("rating", fcQ,
            new org.apache.lucene.facet.range.DoubleRange("<5", 0.0, true, 5.0, false),
            new org.apache.lucene.facet.range.DoubleRange("5-15", 5.0, true, 15.0, true),
            new org.apache.lucene.facet.range.DoubleRange(">15", 15.0, false, 25.0, true));
        printFacet("range-double", doubleRanges.getTopChildren(10, "rating"));

        DrillDownQuery dsTaxoQuery = new DrillDownQuery(config, q);
        dsTaxoQuery.add("brand", "b0");
        dsTaxoQuery.add("cat", "c0");
        DrillSideways.DrillSidewaysResult dsTaxo = new DrillSideways(searcher, config, taxoReader).search(dsTaxoQuery, 10);
        out.println("ds-taxo-hits=" + dsTaxo.hits.totalHits.value());
        printFacet("ds-taxo-brand", dsTaxo.facets.getTopChildren(10, "brand"));
        printFacet("ds-taxo-cat", dsTaxo.facets.getTopChildren(10, "cat"));

        DrillDownQuery dsSsdvQuery = new DrillDownQuery(config, q);
        dsSsdvQuery.add("ssdv_brand", "b0");
        dsSsdvQuery.add("ssdv_cat", "c0");
        DrillSideways.DrillSidewaysResult dsSsdv = new DrillSideways(searcher, config, ssdvState).search(dsSsdvQuery, 10);
        out.println("ds-ssdv-hits=" + dsSsdv.hits.totalHits.value());
        printFacet("ds-ssdv-brand", dsSsdv.facets.getTopChildren(10, "ssdv_brand"));
        printFacet("ds-ssdv-cat", dsSsdv.facets.getTopChildren(10, "ssdv_cat"));

        printFacet("assoc-int-sum", new TaxonomyFacetIntAssociations("$facets.int", taxoReader, config, fcQ, AssociationAggregationFunction.SUM).getTopChildren(10, "int_assoc"));
        printFacet("assoc-int-max", new TaxonomyFacetIntAssociations("$facets.int", taxoReader, config, fcQ, AssociationAggregationFunction.MAX).getTopChildren(10, "int_assoc"));
        printFacet("assoc-float-sum", new TaxonomyFacetFloatAssociations("$facets.float", taxoReader, config, fcQ, AssociationAggregationFunction.SUM).getTopChildren(10, "float_assoc"));
        printFacet("assoc-float-max", new TaxonomyFacetFloatAssociations("$facets.float", taxoReader, config, fcQ, AssociationAggregationFunction.MAX).getTopChildren(10, "float_assoc"));
      }
    }
  }

  // ---- highlighter and memory index

  static final String[] HIGHLIGHT_FIXED = {
    "Dr. Smith tested Apache Lucene at 3.14 p.m. today. Fast search engines highlight each matching passage accurately, e.g. with UnifiedHighlighter!",
    "In der gro\u00dfen Stra\u00dfe pr\u00fcft man das Caf\u00e9 und die Suche. Eine schnelle Suchmaschine liefert gute Ergebnisse mit pr\u00e4zisen Treffern.",
    "L'algorithme de recherche rapide trouve chaque document au caf\u00e9. Lucene propose un surligneur performant pour les requ\u00eates complexes.",
    "\u65e5\u672c\u8a9e\u306e\u691c\u7d22\u30a8\u30f3\u30b8\u30f3\u3002\u9ad8\u901f\u306a\u30cf\u30a4\u30e9\u30a4\u30c8\u3002",
  };

  static void writeHighlight(Path path) throws IOException {
    FieldType withOffsets = new FieldType(TextField.TYPE_STORED);
    withOffsets.setIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
    withOffsets.freeze();
    FieldType withTv = new FieldType(TextField.TYPE_STORED);
    withTv.setStoreTermVectors(true);
    withTv.setStoreTermVectorPositions(true);
    withTv.setStoreTermVectorOffsets(true);
    withTv.freeze();
    String[] vocab = {"lucene", "fast", "search", "engine", "highlight", "highlighter", "document", "query", "passage", "vector"};
    Dice d = new Dice(17);
    try (Directory dir = FSDirectory.open(path); IndexWriter w = writer(dir, false)) {
      for (int i = 0; i < 30; i++) {
        String text;
        if (i < HIGHLIGHT_FIXED.length) {
          text = HIGHLIGHT_FIXED[i];
        } else {
          List<String> sentences = new ArrayList<>();
          for (int s = 0, count = 3 + d.next(5); s < count; s++) {
            int len = 5 + d.next(6);
            String[] words = new String[len];
            for (int k = 0; k < len; k++) words[k] = d.next(2) == 0 ? vocab[d.next(vocab.length)] : word(d.next(200));
            words[0] = Character.toUpperCase(words[0].charAt(0)) + words[0].substring(1); // a sentence begins with a capital
            sentences.add(String.join(" ", words));
          }
          text = String.join(". ", sentences) + ".";
        }
        Document doc = new Document();
        doc.add(new StringField("id", Integer.toString(i), Field.Store.YES));
        doc.add(new TextField("body", text, Field.Store.YES));
        doc.add(new Field("body_offsets", text, withOffsets));
        doc.add(new Field("body_tv", text, withTv));
        if (i % 5 == 0) {
          String second = "Second value for fast search engine highlight document query.";
          doc.add(new TextField("body", second, Field.Store.YES));
          doc.add(new Field("body_offsets", second, withOffsets));
          doc.add(new Field("body_tv", second, withTv));
        }
        w.addDocument(doc);
        if (i == 15) w.commit();
      }
      for (int i = 0; i < 30; i += 11) w.deleteDocuments(new Term("id", Integer.toString(i)));
      w.commit();
    }
  }

  record NamedQuery(String name, Query query) {}

  static NamedQuery[] highlightQueries(String field) {
    return new NamedQuery[] {
      new NamedQuery("term", new TermQuery(new Term(field, "search"))),
      new NamedQuery("bool", new BooleanQuery.Builder().add(new TermQuery(new Term(field, "search")), BooleanClause.Occur.SHOULD).add(new TermQuery(new Term(field, "engine")), BooleanClause.Occur.SHOULD).build()),
      new NamedQuery("phrase", new PhraseQuery(field, "fast", "search")),
      new NamedQuery("prefix", new PrefixQuery(new Term(field, "high"))),
      new NamedQuery("multi", new BooleanQuery.Builder().add(new TermQuery(new Term(field, "lucene")), BooleanClause.Occur.MUST).add(new TermQuery(new Term(field, "document")), BooleanClause.Occur.SHOULD).add(new PhraseQuery(field, "fast", "search"), BooleanClause.Occur.SHOULD).build()),
    };
  }

  static void readHighlight(Path path) throws Exception {
    Analyzer analyzer = new StandardAnalyzer();
    try (Directory dir = FSDirectory.open(path)) {
      try (CheckIndex check = new CheckIndex(dir)) { out.println("clean-highlight " + check.checkIndex().clean); }
      try (DirectoryReader reader = DirectoryReader.open(dir)) {
        out.println("highlight docs=" + reader.numDocs());
        IndexSearcher searcher = new IndexSearcher(reader);
        searcher.setQueryCache(null);
        StoredFields stored = reader.storedFields();

        UnifiedHighlighter uhSentence = UnifiedHighlighter.builder(searcher, analyzer).build();
        for (String field : new String[] {"body", "body_offsets", "body_tv"}) {
          for (NamedQuery nq : highlightQueries(field)) {
            TopDocs top = searcher.search(nq.query(), 50, Sort.INDEXORDER);
            String[] snippets = uhSentence.highlight(field, nq.query(), top, 2);
            for (int k = 0; k < snippets.length; k++) out.println("uh-" + field + "-" + nq.name() + "-" + k + " " + (snippets[k] == null ? "<null>" : snippets[k]));
          }
        }

        // the terms of a passage told apart, where the text is analyzed again
        UnifiedHighlighter uhBest = UnifiedHighlighter.builder(searcher, analyzer).withPassageRelevancyOverSpeed(false).withWeightMatches(false).build();
        for (NamedQuery nq : highlightQueries("body")) {
          TopDocs top = searcher.search(nq.query(), 50, Sort.INDEXORDER);
          String[] snippets = uhBest.highlight("body", nq.query(), top, 1);
          for (int k = 0; k < snippets.length; k++) out.println("uh-body-best-" + nq.name() + "-" + k + " " + (snippets[k] == null ? "<null>" : snippets[k]));
        }

        UnifiedHighlighter uhWord = UnifiedHighlighter.builder(searcher, analyzer).withBreakIterator(() -> BreakIterator.getWordInstance(Locale.ROOT)).build();
        {
          Query qBoolOffsets = highlightQueries("body_offsets")[1].query();
          TopDocs top = searcher.search(qBoolOffsets, 50, Sort.INDEXORDER);
          String[] snippets = uhWord.highlight("body_offsets", qBoolOffsets, top, 2);
          for (int k = 0; k < snippets.length; k++) out.println("uh-body_offsets-word-bool-" + k + " " + (snippets[k] == null ? "<null>" : snippets[k]));
        }

        FastVectorHighlighter fvh = new FastVectorHighlighter(true, true, new SimpleFragListBuilder(), new SimpleFragmentsBuilder(new BreakIteratorBoundaryScanner(BreakIterator.getWordInstance(Locale.ROOT))));
        for (NamedQuery nq : highlightQueries("body_tv")) {
          TopDocs top = searcher.search(nq.query(), 50, Sort.INDEXORDER);
          FieldQuery fq = fvh.getFieldQuery(nq.query(), reader);
          for (ScoreDoc hit : top.scoreDocs) {
            String[] frags = fvh.getBestFragments(fq, reader, hit.doc, "body_tv", 80, 2);
            out.println("fvh-" + nq.name() + "-" + hit.doc + " " + (frags == null ? "<null>" : String.join(" | ", frags)));
          }
        }

        for (NamedQuery nq : highlightQueries("body")) {
          TopDocs top = searcher.search(nq.query(), 50, Sort.INDEXORDER);
          Highlighter hl = new Highlighter(new SimpleHTMLFormatter("<b>", "</b>"), new QueryScorer(nq.query(), reader, "body"));
          hl.setTextFragmenter(new SimpleFragmenter(80));
          for (ScoreDoc hit : top.scoreDocs) {
            String text = stored.document(hit.doc).get("body");
            String[] frags = hl.getBestFragments(analyzer, "body", text, 2);
            out.println("orig-" + nq.name() + "-" + hit.doc + " " + (frags == null ? "<null>" : String.join(" | ", frags)));
          }
        }

        MatchHighlighter mh = new MatchHighlighter(searcher, analyzer)
            .appendFieldHighlighter(FieldValueHighlighters.highlighted(80, 2, new org.apache.lucene.search.matchhighlight.PassageFormatter("...", "<b>", "</b>"), _ -> true))
            .appendFieldHighlighter(FieldValueHighlighters.skipRemaining());
        for (String field : new String[] {"body", "body_offsets"}) {
          for (NamedQuery nq : highlightQueries(field)) {
            TopDocs top = searcher.search(nq.query(), 50, Sort.INDEXORDER);
            for (MatchHighlighter.DocHighlights dh : mh.highlight(top, nq.query()).toList()) {
              Map<String, List<String>> sortedFields = new TreeMap<>(dh.fields);
              for (Map.Entry<String, List<String>> entry : sortedFields.entrySet()) {
                out.println("match-" + field + "-" + nq.name() + "-" + dh.docId + " " + entry.getKey() + ":" + String.join(" | ", entry.getValue()));
              }
            }
          }
        }

        for (int idx = 0; idx < 3; idx++) {
          MemoryIndex mi = new MemoryIndex(true, true);
          mi.addField("body", HIGHLIGHT_FIXED[idx], analyzer);
          mi.freeze();
          for (NamedQuery nq : highlightQueries("body")) {
            float score = mi.search(nq.query());
            out.println("memory-" + idx + "-" + nq.name() + " " + String.format(Locale.ROOT, "%08x", Float.floatToIntBits(score)));
          }
        }
      }
    }
  }

  // ---- join and grouping

  static List<Document> joinBlock(int i, Dice d, int tagSeed) {
    int childCount = 1 + d.next(6);
    String[] colors = {"red", "blue", "green", "black", "white"};
    String[] words = {"alpha", "beta", "gamma", "delta", "epsilon", "zeta"};
    String key = "k" + (i % 40);
    List<Document> block = new ArrayList<>(childCount + 1);
    for (int c = 0; c < childCount; c++) {
      Document child = new Document();
      String color = colors[d.next(colors.length)];
      int size = 1 + d.next(50);
      child.add(new StringField("type", "child", Field.Store.NO));
      child.add(new StringField("block_id", Integer.toString(i), Field.Store.NO));
      child.add(new StringField("color", color, Field.Store.NO));
      child.add(new SortedDocValuesField("color", new BytesRef(color)));
      child.add(new IntPoint("size", size));
      child.add(new NumericDocValuesField("size", size));
      child.add(new TextField("text", words[d.next(words.length)] + " " + words[d.next(words.length)], Field.Store.NO));
      child.add(new StringField("join_key", key, Field.Store.NO));
      child.add(new SortedDocValuesField("join_key", new BytesRef(key)));
      block.add(child);
    }
    Document parent = new Document();
    parent.add(new StringField("type", "parent", Field.Store.NO));
    parent.add(new StringField("block_id", Integer.toString(i), Field.Store.NO));
    parent.add(new StringField("id", Integer.toString(i + tagSeed), Field.Store.YES));
    if (i % 13 != 0) {
      String brand = "brand" + d.next(10);
      parent.add(new StringField("brand", brand, Field.Store.NO));
      parent.add(new SortedDocValuesField("brand", new BytesRef(brand)));
    }
    String category = "cat" + d.next(8);
    parent.add(new StringField("category", category, Field.Store.NO));
    parent.add(new SortedDocValuesField("category", new BytesRef(category)));
    int price = 10 + d.next(500);
    parent.add(new IntPoint("price", price));
    parent.add(new NumericDocValuesField("price", price));
    parent.add(new TextField("text", words[d.next(words.length)], Field.Store.NO));
    parent.add(new StringField("join_key", key, Field.Store.NO));
    parent.add(new SortedDocValuesField("join_key", new BytesRef(key)));
    block.add(parent);
    return block;
  }

  static void writeJoin(Path path) throws IOException {
    Dice d = new Dice(23);
    try (Directory dir = FSDirectory.open(path); IndexWriter w = writer(dir, false)) {
      for (int i = 0; i < 200; i++) {
        w.addDocuments(joinBlock(i, d, 0));
        if (i == 99) w.commit();
      }
      w.commit();
      for (int i = 10; i < 200; i += 37) w.deleteDocuments(new Term("block_id", Integer.toString(i)));
      for (int i = 15; i < 180; i += 41) w.updateDocuments(new Term("block_id", Integer.toString(i)), joinBlock(i, d, 1000));
      w.commit();
    }
  }

  static void printHits(String tag, IndexSearcher s, Query q, int n, Sort sort) throws IOException {
    TopDocs top = sort == null ? s.search(q, n) : s.search(q, n, sort);
    StringBuilder line = new StringBuilder(tag).append(' ').append(s.count(q)).append(':');
    for (ScoreDoc hit : top.scoreDocs)
      line.append(' ').append(hit.doc).append('/').append(sort == null ? String.format(Locale.ROOT, "%08x", Float.floatToRawIntBits(hit.score)) : "s");
    out.println(line);
  }

  static void printGroups(String tag, TopGroups<BytesRef> groups, Collection<BytesRef> allGroups, Bits heads) {
    out.println(tag + " hits=" + groups.totalHitCount + " grouped=" + groups.totalGroupedHitCount + " groups=" + groups.groups.length + " totalGroups=" + (groups.totalGroupCount == null ? "null" : groups.totalGroupCount));
    for (GroupDocs<BytesRef> g : groups.groups) {
      StringBuilder line = new StringBuilder("  ").append(g.groupValue() == null ? "<null>" : g.groupValue().utf8ToString()).append(" total=").append(g.totalHits().value()).append(" max=").append(Float.isNaN(g.maxScore()) ? "NaN" : String.format(Locale.ROOT, "%08x", Float.floatToRawIntBits(g.maxScore()))).append(':');
      for (ScoreDoc sd : g.scoreDocs()) line.append(' ').append(sd.doc);
      out.println(line);
    }
    if (allGroups != null) out.println(tag + "-all-groups " + allGroups.size());
    if (heads != null) {
      int count = 0;
      for (int i = 0; i < heads.length(); i++) if (heads.get(i)) count++;
      out.println(tag + "-heads " + count);
    }
  }

  static void readJoin(Path path) throws IOException {
    try (Directory dir = FSDirectory.open(path)) {
      try (CheckIndex check = new CheckIndex(dir)) { out.println("clean-join " + check.checkIndex().clean); }
      try (DirectoryReader reader = DirectoryReader.open(dir)) {
        BitSetProducer parentsFilter = new QueryBitSetProducer(new TermQuery(new Term("type", "parent")));
        BitSetProducer childrenFilter = new QueryBitSetProducer(new TermQuery(new Term("type", "child")));
        CheckJoinIndex.check(reader, parentsFilter);
        out.println("join docs=" + reader.numDocs() + " maxDoc=" + reader.maxDoc());

        IndexSearcher s = new IndexSearcher(reader);
        s.setQueryCache(null);
        Query childQuery = new BooleanQuery.Builder()
            .add(new TermQuery(new Term("type", "child")), BooleanClause.Occur.FILTER)
            .add(new BooleanQuery.Builder()
                .add(new TermQuery(new Term("text", "alpha")), BooleanClause.Occur.SHOULD)
                .add(new TermQuery(new Term("color", "red")), BooleanClause.Occur.SHOULD)
                .build(), BooleanClause.Occur.MUST)
            .build();
        Query parentTypeQuery = new TermQuery(new Term("type", "parent"));

        for (org.apache.lucene.search.join.ScoreMode mode : new org.apache.lucene.search.join.ScoreMode[] {
            org.apache.lucene.search.join.ScoreMode.None,
            org.apache.lucene.search.join.ScoreMode.Avg,
            org.apache.lucene.search.join.ScoreMode.Max,
            org.apache.lucene.search.join.ScoreMode.Total,
            org.apache.lucene.search.join.ScoreMode.Min}) {
          printHits("parent-" + mode, s, new ToParentBlockJoinQuery(childQuery, parentsFilter, mode), 10, null);
        }

        Query parentMax = new ToParentBlockJoinQuery(childQuery, parentsFilter, org.apache.lucene.search.join.ScoreMode.Max);
        printHits("parent-sort-size-min", s, parentMax, 10, new Sort(new ToParentBlockJoinSortField("size", SortField.Type.INT, false, false, parentsFilter, childrenFilter), SortField.FIELD_DOC));
        printHits("parent-sort-size-max", s, parentMax, 10, new Sort(new ToParentBlockJoinSortField("size", SortField.Type.INT, true, true, parentsFilter, childrenFilter), SortField.FIELD_DOC));
        printHits("parent-sort-color-min", s, parentMax, 10, new Sort(new ToParentBlockJoinSortField("color", SortField.Type.STRING, false, false, parentsFilter, childrenFilter), SortField.FIELD_DOC));
        printHits("parent-sort-color-max", s, parentMax, 10, new Sort(new ToParentBlockJoinSortField("color", SortField.Type.STRING, true, true, parentsFilter, childrenFilter), SortField.FIELD_DOC));

        Query parentBrand = new BooleanQuery.Builder()
            .add(parentTypeQuery, BooleanClause.Occur.MUST)
            .add(new TermQuery(new Term("brand", "brand1")), BooleanClause.Occur.MUST)
            .build();
        printHits("to-child", s, new ToChildBlockJoinQuery(parentBrand, parentsFilter), 15, null);

        TopDocs oneParent = s.search(new TermQuery(new Term("id", "20")), 1);
        int parentDocId = oneParent.scoreDocs[0].doc;
        printHits("parent-children", s, new ParentChildrenBlockJoinQuery(parentsFilter, childQuery, parentDocId), 10, null);

        Query fromQuery = new TermQuery(new Term("color", "blue"));
        printHits("join-terms-none", s, JoinUtil.createJoinQuery("join_key", false, "join_key", fromQuery, s, org.apache.lucene.search.join.ScoreMode.None), 10, null);
        printHits("join-terms-avg", s, JoinUtil.createJoinQuery("join_key", false, "join_key", fromQuery, s, org.apache.lucene.search.join.ScoreMode.Avg), 10, null);

        SortedDocValues[] leafDvs = new SortedDocValues[reader.leaves().size()];
        for (int i = 0; i < leafDvs.length; i++) leafDvs[i] = DocValues.getSorted(reader.leaves().get(i).reader(), "join_key");
        OrdinalMap ordinalMap = OrdinalMap.build(null, leafDvs, PackedInts.DEFAULT);
        printHits("join-ord-none", s, JoinUtil.createJoinQuery("join_key", fromQuery, parentTypeQuery, s, org.apache.lucene.search.join.ScoreMode.None, ordinalMap), 10, null);
        printHits("join-ord-max", s, JoinUtil.createJoinQuery("join_key", fromQuery, parentTypeQuery, s, org.apache.lucene.search.join.ScoreMode.Max, ordinalMap), 10, null);

        GroupingSearch gsRel = new GroupingSearch("brand").setGroupDocsLimit(3).setAllGroups(true).setAllGroupHeads(true);
        printGroups("group-rel", gsRel.search(s, parentTypeQuery, 0, 12), gsRel.getAllMatchingGroups(), gsRel.getAllGroupHeads());

        GroupingSearch gsPrice = new GroupingSearch("brand").setGroupSort(new Sort(new SortField("price", SortField.Type.INT), SortField.FIELD_DOC)).setSortWithinGroup(new Sort(new SortField("price", SortField.Type.INT, true), SortField.FIELD_DOC)).setGroupDocsLimit(3).setAllGroups(true).setAllGroupHeads(true);
        printGroups("group-price", gsPrice.search(s, parentTypeQuery, 0, 12), gsPrice.getAllMatchingGroups(), gsPrice.getAllGroupHeads());

        Weight endDocsWeight = s.createWeight(s.rewrite(parentTypeQuery), ScoreMode.COMPLETE_NO_SCORES, 1);
        BlockGroupingCollectorManager<BytesRef> blockMgr = new BlockGroupingCollectorManager<>(new Sort(new SortField("price", SortField.Type.INT), SortField.FIELD_DOC), 0, 10, false, endDocsWeight, Sort.INDEXORDER, 0, 3);
        printGroups("group-block", s.search(childQuery, blockMgr), null, null);

        for (boolean byCount : new boolean[] {true, false}) {
          GroupedFacetResult gfr = s.search(parentTypeQuery, new TermGroupFacetCollectorManager("brand", "category", false, null, 20, 0, byCount));
          StringBuilder line = new StringBuilder("group-facet-").append(byCount).append(" total=").append(gfr.getTotalCount()).append(" missing=").append(gfr.getTotalMissingCount()).append(':');
          for (GroupedFacetResult.FacetEntry entry : gfr.getFacetEntries(0, 20))
            line.append(' ').append(entry.value().utf8ToString()).append('=').append(entry.count());
          out.println(line);
        }
      }
    }
  }

  // ---- suggest

  static final String[] SUGGEST_WORDS = {"alpha", "alpine", "amber", "anchor", "apple", "apricot", "arrow", "aspen", "atlas", "azure", "beacon", "berry", "birch", "bison", "bloom", "cedar"};
  static final String[] SUGGEST_CONTEXTS = {"books", "games", "music", "news", "sports"};

  static final class SuggestCodec extends Lucene104Codec {
    final PostingsFormat completion = new Completion104PostingsFormat();
    @Override public PostingsFormat getPostingsFormatForField(String field) {
      return field.equals("suggest") || field.equals("ctx_suggest") ? completion : super.getPostingsFormatForField(field);
    }
  }

  record SuggestItem(String text, long weight, BytesRef payload, Set<BytesRef> contexts) {}

  static final class SuggestItems implements InputIterator {
    final List<SuggestItem> items;
    final boolean hasPayloads, hasContexts;
    int index = -1;
    SuggestItems(List<SuggestItem> items, boolean hasPayloads, boolean hasContexts) {
      this.items = items; this.hasPayloads = hasPayloads; this.hasContexts = hasContexts;
    }
    @Override public BytesRef next() { return ++index < items.size() ? new BytesRef(items.get(index).text()) : null; }
    @Override public long weight() { return items.get(index).weight(); }
    @Override public BytesRef payload() { return items.get(index).payload(); }
    @Override public boolean hasPayloads() { return hasPayloads; }
    @Override public Set<BytesRef> contexts() { return items.get(index).contexts(); }
    @Override public boolean hasContexts() { return hasContexts; }
  }

  static void deleteTree(Path dir) throws IOException {
    if (!Files.exists(dir)) return;
    try (var walk = Files.walk(dir)) {
      for (Path p : walk.sorted(java.util.Comparator.reverseOrder()).toList()) Files.delete(p);
    }
  }

  static void writeSuggest(Path path) throws IOException {
    Files.createDirectories(path);
    Dice d = new Dice(29);
    Analyzer analyzer = new CompletionAnalyzer(new StandardAnalyzer());
    try (Directory dir = FSDirectory.open(path.resolve("index"))) {
      IndexWriterConfig cfg = new IndexWriterConfig(analyzer);
      cfg.setMaxBufferedDocs(512);
      cfg.setRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH);
      LogDocMergePolicy mp = new LogDocMergePolicy(); mp.setMergeFactor(5); cfg.setMergePolicy(mp);
      cfg.setUseCompoundFile(false);
      cfg.setMergeScheduler(new SerialMergeScheduler());
      cfg.setCodec(new SuggestCodec());
      try (IndexWriter w = new IndexWriter(dir, cfg)) {
        for (int i = 0; i < 200; i++) {
          Document doc = new Document();
          doc.add(new StringField("id", Integer.toString(i), Field.Store.YES));
          doc.add(new StringField("category", "cat" + (i % 5), Field.Store.NO));
          int nPhrases = 1 + d.next(2);
          for (int p = 0; p < nPhrases; p++) {
            String phrase = SUGGEST_WORDS[d.next(SUGGEST_WORDS.length)] + " " + SUGGEST_WORDS[d.next(SUGGEST_WORDS.length)];
            int weight = 10 + d.next(500);
            doc.add(new SuggestField("suggest", phrase, weight));
            String c1 = SUGGEST_CONTEXTS[d.next(SUGGEST_CONTEXTS.length)];
            String c2 = SUGGEST_CONTEXTS[d.next(SUGGEST_CONTEXTS.length)];
            doc.add(new ContextSuggestField("ctx_suggest", phrase, weight, c1, c2));
          }
          w.addDocument(doc);
          if (i == 99) w.commit();
        }
        w.commit();
        for (int i = 0; i < 200; i += 19) w.deleteDocuments(new Term("id", Integer.toString(i)));
        w.commit();
      }
    }

    List<SuggestItem> items = new ArrayList<>();
    for (int i = 0; i < 60; i++) {
      String phrase = SUGGEST_WORDS[d.next(SUGGEST_WORDS.length)] + " " + SUGGEST_WORDS[d.next(SUGGEST_WORDS.length)];
      long weight = 5 + d.next(200);
      BytesRef payload = new BytesRef("p" + i);
      Set<BytesRef> ctxs = new HashSet<>();
      ctxs.add(new BytesRef(SUGGEST_CONTEXTS[d.next(SUGGEST_CONTEXTS.length)]));
      if (d.next(2) == 0) ctxs.add(new BytesRef(SUGGEST_CONTEXTS[d.next(SUGGEST_CONTEXTS.length)]));
      items.add(new SuggestItem(phrase, weight, payload, ctxs));
    }

    Path tempPath = path.resolve("tmp");
    try (Directory tmp = FSDirectory.open(tempPath)) {
      AnalyzingSuggester analyzing = new AnalyzingSuggester(tmp, "an", new StandardAnalyzer());
      analyzing.build(new SuggestItems(items, true, false));
      try (var os = Files.newOutputStream(path.resolve("analyzing.bin"))) { analyzing.store(os); }
    }
    deleteTree(tempPath);

    try (AnalyzingInfixSuggester infix = new AnalyzingInfixSuggester(FSDirectory.open(path.resolve("infix")), new StandardAnalyzer(), new StandardAnalyzer(), 3, true)) {
      infix.build(new SuggestItems(items, true, true));
    }
  }

  static final class CategoryBitsProducer extends BitsProducer {
    final String field, value;
    CategoryBitsProducer(String field, String value) { this.field = field; this.value = value; }
    @Override public Bits getBits(LeafReaderContext context) throws IOException {
      FixedBitSet bits = new FixedBitSet(context.reader().maxDoc());
      Terms terms = context.reader().terms(field);
      if (terms != null) {
        TermsEnum te = terms.iterator();
        if (te.seekExact(new BytesRef(value))) {
          PostingsEnum pe = te.postings(null, PostingsEnum.NONE);
          int doc;
          while ((doc = pe.nextDoc()) != DocIdSetIterator.NO_MORE_DOCS) bits.set(doc);
        }
      }
      return bits;
    }
  }

  static void printSuggest(String tag, SuggestIndexSearcher s, CompletionQuery q, int n, boolean skipDuplicates) throws IOException {
    TopSuggestDocs top = s.suggest(q, n, skipDuplicates);
    StringBuilder line = new StringBuilder(tag).append(' ').append(top.totalHits.value()).append(':');
    for (TopSuggestDocs.SuggestScoreDoc sd : top.scoreLookupDocs())
      line.append(' ').append(sd.key.toString().replace(' ', '_')).append('/').append(sd.doc).append('/').append(String.format(Locale.ROOT, "%08x", Float.floatToRawIntBits(sd.score))).append('/').append(sd.context == null ? "<null>" : sd.context);
    out.println(line);
  }

  static void printLookup(String tag, List<Lookup.LookupResult> results) {
    StringBuilder line = new StringBuilder(tag).append(' ').append(results.size()).append(':');
    for (Lookup.LookupResult r : results)
      line.append(' ').append(r.key.toString().replace(' ', '_')).append('/').append(r.highlightKey == null ? "<null>" : r.highlightKey.toString().replace(' ', '_')).append('/').append(r.value).append('/').append(r.payload == null ? "<null>" : r.payload.utf8ToString());
    out.println(line);
  }

  static void readSuggest(Path path) throws IOException {
    Analyzer analyzer = new CompletionAnalyzer(new StandardAnalyzer());
    try (Directory dir = FSDirectory.open(path.resolve("index"))) {
      try (CheckIndex check = new CheckIndex(dir)) { out.println("clean-suggest " + check.checkIndex().clean); }
      try (DirectoryReader reader = DirectoryReader.open(dir)) {
        out.println("suggest docs=" + reader.numDocs() + " maxDoc=" + reader.maxDoc());
        for (int li = 0; li < reader.leaves().size(); li++) {
          LeafReader leaf = reader.leaves().get(li).reader();
          for (String field : new String[] {"suggest", "ctx_suggest"}) {
            if (leaf.terms(field) instanceof CompletionTerms ct)
              out.println("completion-terms leaf=" + li + " field=" + field + " type=" + ct.getType() + " min=" + ct.getMinWeight() + " max=" + ct.getMaxWeight());
          }
        }

        SuggestIndexSearcher s = new SuggestIndexSearcher(reader);
        s.setQueryCache(null);
        for (String prefix : new String[] {"a", "al", "ap"}) {
          for (boolean skipDup : new boolean[] {false, true})
            printSuggest("prefix-" + prefix + "-" + skipDup, s, new PrefixCompletionQuery(analyzer, new Term("suggest", prefix)), 10, skipDup);
        }
        for (boolean skipDup : new boolean[] {false, true})
          printSuggest("fuzzy-aple-" + skipDup, s, new FuzzyCompletionQuery(analyzer, new Term("suggest", "aple")), 10, skipDup);
        printSuggest("regex-a[lp]", s, new RegexCompletionQuery(new Term("suggest", "a[lp]")), 10, false);

        ContextQuery ctxSingle = new ContextQuery(new PrefixCompletionQuery(analyzer, new Term("ctx_suggest", "a")));
        ctxSingle.addContext("books");
        printSuggest("ctx-single", s, ctxSingle, 10, false);

        ContextQuery ctxBoost = new ContextQuery(new PrefixCompletionQuery(analyzer, new Term("ctx_suggest", "a")));
        ctxBoost.addContext("books", 2.0f);
        ctxBoost.addContext("music", 1.5f);
        printSuggest("ctx-boost", s, ctxBoost, 10, false);

        ContextQuery ctxNonExact = new ContextQuery(new PrefixCompletionQuery(analyzer, new Term("ctx_suggest", "a")));
        ctxNonExact.addContext("b", 1.0f, false);
        printSuggest("ctx-nonexact", s, ctxNonExact, 10, false);

        ContextQuery ctxMandatory = new ContextQuery(new PrefixCompletionQuery(analyzer, new Term("ctx_suggest", "a")));
        ctxMandatory.addContext("books", 2.0f, true);
        ctxMandatory.addContext("games", 1.0f, false);
        printSuggest("ctx-multi", s, ctxMandatory, 10, false);

        BitsProducer cat1 = new CategoryBitsProducer("category", "cat1");
        printSuggest("prefix-filtered", s, new PrefixCompletionQuery(analyzer, new Term("suggest", "a"), cat1), 10, false);
      }
    }

    Path tempPath = path.resolve("tmp");
    try (Directory tmp = FSDirectory.open(tempPath)) {
      AnalyzingSuggester analyzing = new AnalyzingSuggester(tmp, "an", new StandardAnalyzer());
      try (var is = Files.newInputStream(path.resolve("analyzing.bin"))) { analyzing.load(is); }
      out.println("analyzing-count " + analyzing.getCount());
      for (String prefix : new String[] {"a", "al", "b"})
        printLookup("analyzing-" + prefix, analyzing.lookup(prefix, false, 10));
    }
    deleteTree(tempPath);

    try (AnalyzingInfixSuggester infix = new AnalyzingInfixSuggester(FSDirectory.open(path.resolve("infix")), new StandardAnalyzer(), new StandardAnalyzer(), 3, true)) {
      out.println("infix-count " + infix.getCount());
      for (String prefix : new String[] {"a", "al", "ap"})
        printLookup("infix-" + prefix, infix.lookup(prefix, 10, true, true));
      Set<BytesRef> ctx = new HashSet<>(); ctx.add(new BytesRef("books")); ctx.add(new BytesRef("music"));
      printLookup("infix-ctx", infix.lookup("a", ctx, 10, true, true));
    }
  }
}
