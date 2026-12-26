// The Java side of speed-check.cs: the same measures, by the same names, on an index that speed-check.cs has built and kept with --index.
//
// java -cp <classes> SpeedCheck <index> [--only <regex>] [--mmap] [--sorted] [--threads 1] [--out <file.tsv>]
//
// Warms up longer than the C# does, because the second compiler of Java starts later. What it allocates and reads is not measured.

import java.io.IOException;
import java.io.UncheckedIOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;
import java.util.regex.Pattern;
import org.apache.lucene.analysis.TokenStream;
import org.apache.lucene.analysis.standard.StandardAnalyzer;
import org.apache.lucene.document.*;
import org.apache.lucene.facet.*;
import org.apache.lucene.facet.range.LongRangeFacetCounts;
import org.apache.lucene.facet.sortedset.*;
import org.apache.lucene.facet.taxonomy.*;
import org.apache.lucene.facet.taxonomy.directory.*;
import org.apache.lucene.index.*;
import org.apache.lucene.queries.function.FunctionScoreQuery;
import org.apache.lucene.queries.spans.*;
import org.apache.lucene.queryparser.classic.QueryParser;
import org.apache.lucene.search.*;
import org.apache.lucene.search.grouping.GroupingSearch;
import org.apache.lucene.search.grouping.TopGroups;
import org.apache.lucene.search.join.QueryBitSetProducer;
import org.apache.lucene.search.join.ToParentBlockJoinQuery;
import org.apache.lucene.search.similarities.ClassicSimilarity;
import org.apache.lucene.search.suggest.analyzing.AnalyzingInfixSuggester;
import org.apache.lucene.search.suggest.document.CompletionAnalyzer;
import org.apache.lucene.search.suggest.document.PrefixCompletionQuery;
import org.apache.lucene.search.suggest.document.SuggestIndexSearcher;
import org.apache.lucene.search.uhighlight.UnifiedHighlighter;
import org.apache.lucene.store.*;
import org.apache.lucene.util.*;

public class SpeedCheck {
  interface Action { int run() throws IOException; }

  static Pattern only;
  static final List<String> results = new ArrayList<>();
  static int next, threads;
  static volatile boolean stop;

  static String option(String[] args, String name, String otherwise) { int i = Arrays.asList(args).indexOf(name); return i < 0 ? otherwise : args[i + 1]; }

  public static void main(String[] args) throws Exception {
    Path path = Path.of(args[0]);
    boolean mapped = Arrays.asList(args).contains("--mmap");
    only = Pattern.compile(option(args, "--only", ""));
    threads = Integer.parseInt(option(args, "--threads", "1"));
    Thread.currentThread().setPriority(Thread.MAX_PRIORITY);
    try (Directory directory = open(path, mapped); DirectoryReader reader = DirectoryReader.open(directory)) {
      System.out.println("Java's Lucene on Java " + Runtime.version() + ", " + reader.maxDoc() + " documents, process " + ProcessHandle.current().pid());
      search(path, reader, mapped);
      if (only.matcher("index again").find()) again(path, reader, mapped, Arrays.asList(args).contains("--sorted"));
    }
    if (option(args, "--out", null) != null) Files.write(Path.of(option(args, "--out", null)), results);
  }

  static Directory open(Path path, boolean mapped) throws IOException { return mapped ? new MMapDirectory(path) : new NIOFSDirectory(path); }

  // deterministic, pronounceable, of the length words have
  static String word(int n) {
    StringBuilder s = new StringBuilder();
    for (long x = n * 2654435761L % 4294967296L | 1; s.length() < 4 + n % 7; x = x * 6364136223846793005L + 1442695040888963407L & Long.MAX_VALUE)
      s.append("bcdfghklmnprstvz".charAt((int) (x >> 40 & 15))).append("aeiou".charAt((int) ((x >> 33 & 1023) % 5)));
    return s.toString();
  }

  static Query term(String word) { return new TermQuery(new Term("text", word)); }

  static Query bool(BooleanClause.Occur occur, String... parts) { BooleanQuery.Builder b = new BooleanQuery.Builder(); for (String part : parts) b.add(term(part), occur); return b.build(); }

  static void search(Path path, DirectoryReader reader, boolean mapped) throws IOException {
    IndexSearcher searcher = new IndexSearcher(reader);
    searcher.setQueryCache(null);
    LeafReader leaf = reader.leaves().get(0).reader();
    String[] words = java.util.stream.IntStream.range(0, 60_000).mapToObj(SpeedCheck::word).distinct().toArray(String[]::new);
    List<String> asked = Files.readAllLines(Path.of(path + ".questions"), StandardCharsets.UTF_8);
    String page = asked.get(0);
    float[][] points = new float[asked.size() - 1][];
    for (int i = 0; i < points.length; i++) { String[] numbers = asked.get(i + 1).split(" "); points[i] = new float[numbers.length]; for (int k = 0; k < numbers.length; k++) points[i][k] = Float.parseFloat(numbers[k]); }
    Query all = MatchAllDocsQuery.INSTANCE;
    Sort byPrice = new Sort(new SortField("price", SortField.Type.INT)), byBrand = new Sort(new SortField("brand", SortField.Type.STRING));
    String often = words[12], often2 = words[25], medium = words[300], medium2 = words[420], rare = words[6000];
    BooleanClause.Occur must = BooleanClause.Occur.MUST, should = BooleanClause.Occur.SHOULD, filter = BooleanClause.Occur.FILTER;

    hits("term, often", searcher, term(often));
    hits("term, rare", searcher, term(rare));
    hits("and, often often", searcher, bool(must, often, often2));
    hits("and, often rare", searcher, bool(must, often, rare));
    hits("and, three", searcher, bool(must, often, often2, medium));
    hits("or, often often", searcher, bool(should, often, often2));
    hits("or, five", searcher, bool(should, often, often2, medium, medium2, rare));
    hits("phrase", searcher, new PhraseQuery("text", often, often2));
    hits("phrase, slop 3", searcher, new PhraseQuery(3, "text", often, often2));
    hits("prefix", searcher, new PrefixQuery(new Term("text", medium.substring(0, 3))));
    hits("fuzzy", searcher, new FuzzyQuery(new Term("text", medium), 1));
    hits("wildcard, in the middle", searcher, new WildcardQuery(new Term("text", "*" + medium.substring(1, 4) + "*")));
    hits("regexp", searcher, new RegexpQuery(new Term("text", often.charAt(0) + "[aeiou].*[" + medium.charAt(0) + rare.charAt(0) + "].")));
    hits("terms in set, 500", searcher, new TermInSetQuery("text", Arrays.stream(words, 1000, 1500).map(BytesRef::new).toList()));
    hits("span near", searcher, new SpanNearQuery(new SpanQuery[] {new SpanTermQuery(new Term("text", often)), new SpanTermQuery(new Term("text", often2))}, 5, false));
    hits("score by field", searcher, FunctionScoreQuery.boostByValue(term(often), DoubleValuesSource.fromIntField("price")));
    hits("range, points", searcher, IntPoint.newRangeQuery("price", 1000, 3000));
    hits("range, doc values", searcher, NumericDocValuesField.newSlowRangeQuery("price", 1000, 3000));
    hits("filter and term", searcher, new BooleanQuery.Builder().add(IntPoint.newRangeQuery("price", 1000, 30000), filter).add(term(often), must).build());
    measure("sort by number", () -> searcher.search(term(often), 20, byPrice).scoreDocs.length);
    measure("sort by string", () -> searcher.search(term(often), 20, byBrand).scoreDocs.length);

    // the way some programs do it: document by document, each match with its score
    IndexSearcher one = new IndexSearcher(reader);
    one.setQueryCache(null);
    one.setSimilarity(new ClassicSimilarity());
    oneByOne("term", one, reader, term(often));
    oneByOne("and", one, reader, bool(must, often, often2));
    oneByOne("or", one, reader, bool(should, often, often2, medium, medium2, rare));
    oneByOne("phrase", one, reader, new PhraseQuery("text", often, often2));
    oneByOne("all with filter", one, reader, new BooleanQuery.Builder().add(all, must).add(term(often), filter).build());
    oneByOne("prefix", one, reader, new PrefixQuery(new Term("text", medium.substring(0, 3))));
    oneByOne("prefix as a set", one, reader, new PrefixQuery(new Term("text", medium.substring(0, 3)), MultiTermQuery.CONSTANT_SCORE_REWRITE));

    measure("count, and", () -> searcher.count(bool(filter, often, often2)));
    measure("count, one word", () -> searcher.count(new TermQuery(new Term("text", often))));
    measure("doc values, numbers", () -> { NumericDocValues v = leaf.getNumericDocValues("price"); long sum = 0; for (int doc = v.nextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = v.nextDoc()) sum += v.longValue(); return (int) sum; });
    measure("doc values, ordinals", () -> { SortedDocValues v = leaf.getSortedDocValues("brand"); int sum = 0; for (int doc = v.nextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = v.nextDoc()) sum += v.ordValue(); return sum; });
    for (String word : new String[] {often, medium}) {
      String[] names = {"documents", "frequencies", "positions"};
      int[] flags = {PostingsEnum.NONE, PostingsEnum.FREQS, PostingsEnum.POSITIONS};
      for (int k = 0; k < 3; k++) {
        int flag = flags[k];
        measure("skip in " + names[k] + ", " + (word.equals(often) ? "often" : "medium"), () -> {
          TermsEnum terms = leaf.terms("text").iterator();
          terms.seekExact(new BytesRef(word));
          int sum = 0;
          PostingsEnum postings = terms.postings(null, flag);
          for (int doc = postings.advance(0); doc != DocIdSetIterator.NO_MORE_DOCS; doc = postings.advance(doc + 5)) sum++;
          return sum;
        });
      }
    }
    measure("postings, positions", () -> {
      TermsEnum terms = leaf.terms("text").iterator();
      terms.seekExact(new BytesRef(often));
      int sum = 0;
      PostingsEnum postings = terms.postings(null, PostingsEnum.POSITIONS);
      while (postings.nextDoc() != DocIdSetIterator.NO_MORE_DOCS) for (int i = postings.freq(); i > 0; i--) sum += postings.nextPosition();
      return sum;
    });
    measure("stored fields, 20", () -> { int sum = 0; for (int i = 0; i < 20; i++) sum += searcher.storedFields().document(next = (next + 7919) % reader.maxDoc()).get("text").length(); return sum; });
    measure("term vector", () -> { int sum = 0; TermsEnum terms = reader.termVectors().get(next = (next + 7919) % reader.maxDoc()).terms("text").iterator(); while (terms.next() != null) sum++; return sum; });
    measure("nearest vectors", () -> searcher.search(new KnnFloatVectorQuery("vector", points[next = (next + 1) % points.length], 20), 20).scoreDocs.length);
    measure("match all", () -> (int) searcher.search(all, 20).totalHits.value());
    StandardAnalyzer analyzer = new StandardAnalyzer();
    measure("analysis", () -> { int sum = 0; try (TokenStream stream = analyzer.tokenStream("text", page)) { stream.reset(); while (stream.incrementToken()) sum++; stream.end(); } return sum; });
    String typed = "+" + often + " +brand:" + medium + " -" + rare + " \"" + often2 + " " + medium + "\"~2";
    measure("parsing a query", () -> { try { return new QueryParser("text", analyzer).parse(typed).hashCode(); } catch (Exception e) { throw new RuntimeException(e); } });
    facets(path, reader, searcher, leaf, term(often), mapped);
    measure("grouping, sorted field", () -> {
      GroupingSearch gs = new GroupingSearch("brand").setGroupDocsLimit(3);
      TopGroups<BytesRef> groups = gs.search(searcher, term(often), 0, 20);
      return groups.groups.length + groups.totalGroupedHitCount;
    });
    Directory directory = reader.directory();
    measure("open the index", () -> { try (DirectoryReader opened = DirectoryReader.open(directory)) { return opened.maxDoc(); } });
    addAndFind(reader, analyzer);
    highlight(Path.of(path + ".texts"), mapped, analyzer, often, medium);
    join(Path.of(path + ".join"), mapped, often);
    suggestCompletion(Path.of(path + ".suggest"), mapped, often);
    suggestInfix(Path.of(path + ".infix"), mapped, analyzer, often);
  }

  static DirectoryReader newest;

  static void addAndFind(DirectoryReader reader, StandardAnalyzer analyzer) throws IOException {
    if (only.matcher("add and find").find() == false) return;
    String[] texts = new String[100];
    for (int i = 0; i < texts.length; i++) texts[i] = reader.storedFields().document(i).get("text");
    IndexWriterConfig config = new IndexWriterConfig(analyzer);
    config.setMergeScheduler(new SerialMergeScheduler());
    try (Directory memory = new ByteBuffersDirectory(); IndexWriter writer = new IndexWriter(memory, config)) {
      newest = DirectoryReader.open(writer);
      measure("add and find", () -> {
        Term id = new Term("id", Integer.toString(++next % texts.length));
        Document doc = new Document();
        doc.add(new StringField("id", id.text(), Field.Store.YES));
        doc.add(new TextField("text", texts[next % texts.length], Field.Store.YES));
        writer.updateDocument(id, doc);
        DirectoryReader newer = DirectoryReader.openIfChanged(newest, writer);
        newest.close();
        newest = newer;
        IndexSearcher searcher = new IndexSearcher(newest);
        searcher.setQueryCache(null);
        return searcher.search(new TermQuery(id), 1).scoreDocs.length;
      });
      newest.close();
    }
  }

  static void suggestCompletion(Path path, boolean mapped, String often) throws IOException {
    if (!Files.isDirectory(path)) return;
    CompletionAnalyzer completionAnalyzer = new CompletionAnalyzer(new StandardAnalyzer());
    try (Directory directory = open(path, mapped); DirectoryReader reader = DirectoryReader.open(directory)) {
      SuggestIndexSearcher suggestSearcher = new SuggestIndexSearcher(reader);
      suggestSearcher.setQueryCache(null);
      PrefixCompletionQuery query = new PrefixCompletionQuery(completionAnalyzer, new Term("suggest", often.substring(0, 3)));
      measure("suggest, completion", () -> suggestSearcher.suggest(query, 10, false).scoreDocs.length);
    }
  }

  static void suggestInfix(Path path, boolean mapped, StandardAnalyzer analyzer, String often) throws IOException {
    if (!Files.isDirectory(path)) return;
    try (AnalyzingInfixSuggester suggester = new AnalyzingInfixSuggester(open(path, mapped), analyzer, analyzer, 4, true)) {
      measure("suggest, infix", () -> suggester.lookup(often.substring(0, 3), 10, true, true).size());
    }
  }

  static void join(Path path, boolean mapped, String often) throws IOException {
    if (!Files.isDirectory(path)) return;
    try (Directory directory = open(path, mapped); DirectoryReader reader = DirectoryReader.open(directory)) {
      IndexSearcher searcher = new IndexSearcher(reader);
      searcher.setQueryCache(null);
      Query parentQuery = new ToParentBlockJoinQuery(new TermQuery(new Term("text", often)), new QueryBitSetProducer(new TermQuery(new Term("type", "parent"))), org.apache.lucene.search.join.ScoreMode.Max);
      measure("join, parent", () -> searcher.search(parentQuery, 20).scoreDocs.length);
    }
  }

  static void highlight(Path path, boolean mapped, StandardAnalyzer analyzer, String often, String medium) throws IOException {
    if (!Files.isDirectory(path)) return;
    try (Directory directory = open(path, mapped); DirectoryReader reader = DirectoryReader.open(directory)) {
      IndexSearcher searcher = new IndexSearcher(reader);
      searcher.setQueryCache(null);
      for (String[] row : new String[][] {{"highlight, stored text", "text"}, {"highlight, postings offsets", "offsets"}}) {
        Query query = new BooleanQuery.Builder().add(new TermQuery(new Term(row[1], often)), BooleanClause.Occur.SHOULD).add(new TermQuery(new Term(row[1], medium)), BooleanClause.Occur.SHOULD).build();
        TopDocs hits = searcher.search(query, 20);
        UnifiedHighlighter highlighter = UnifiedHighlighter.builder(searcher, analyzer).build();
        measure(row[0], () -> { int sum = 0; for (String text : highlighter.highlight(row[1], query, hits, 2)) sum += text.length(); return sum; });
      }
    }
  }

  static FacetsConfig facetsConfig() {
    FacetsConfig config = new FacetsConfig();
    config.setHierarchical("category", true);
    config.setIndexFieldName("ssdv_brand", "$facets.ssdv");
    config.setIndexFieldName("ssdv_cat", "$facets.ssdv");
    return config;
  }

  static void facets(Path path, DirectoryReader reader, IndexSearcher searcher, LeafReader leaf, Query oftenQuery, boolean mapped) throws IOException {
    FacetsConfig config = facetsConfig();
    org.apache.lucene.facet.range.LongRange[] priceRanges = {
      new org.apache.lucene.facet.range.LongRange("<10k", 0, true, 10_000, false),
      new org.apache.lucene.facet.range.LongRange("10k-25k", 10_000, true, 25_000, false),
      new org.apache.lucene.facet.range.LongRange("25k-50k", 25_000, true, 50_000, false),
      new org.apache.lucene.facet.range.LongRange("50k-75k", 50_000, true, 75_000, false),
      new org.apache.lucene.facet.range.LongRange(">=75k", 75_000, true, 100_000, true),
    };
    measure("facets, ranges", () -> {
      FacetsCollector fc = searcher.search(oftenQuery, new FacetsCollectorManager());
      return new LongRangeFacetCounts("price", fc, priceRanges).getTopChildren(10, "price").childCount;
    });
    Path taxoPath = Path.of(path + ".taxo");
    if (Files.exists(taxoPath)) {
      try (Directory taxoDir = open(taxoPath, mapped); DirectoryTaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoDir)) {
        measure("facets, taxonomy", () -> {
          FacetsCollector fc = searcher.search(oftenQuery, new FacetsCollectorManager());
          Facets facets = new FastTaxonomyFacetCounts(taxoReader, config, fc);
          return facets.getTopChildren(10, "brand").childCount + facets.getTopChildren(10, "category").childCount;
        });
        DrillDownQuery drillDown = new DrillDownQuery(config, oftenQuery);
        drillDown.add("category", "c0");
        DrillSideways drillSideways = new DrillSideways(searcher, config, taxoReader);
        measure("facets, drill sideways", () -> {
          DrillSideways.DrillSidewaysResult res = drillSideways.search(drillDown, 20);
          return res.hits.scoreDocs.length + res.facets.getTopChildren(10, "brand").childCount;
        });
      }
    }
    if (leaf.getFieldInfos().fieldInfo("$facets.ssdv") != null) {
      SortedSetDocValuesReaderState ssdvState = new DefaultSortedSetDocValuesReaderState(reader, "$facets.ssdv", config);
      measure("facets, sorted set", () -> {
        FacetsCollector fc = searcher.search(oftenQuery, new FacetsCollectorManager());
        Facets facets = new SortedSetDocValuesFacetCounts(ssdvState, fc);
        return facets.getTopChildren(10, "ssdv_brand").childCount + facets.getTopChildren(10, "ssdv_cat").childCount;
      });
    }
  }

  static void hits(String name, IndexSearcher searcher, Query query) throws IOException { measure(name, () -> searcher.search(query, 20).scoreDocs.length); }

  static void oneByOne(String name, IndexSearcher one, DirectoryReader reader, Query query) throws IOException {
    measure("one by one, " + name, () -> {
      Scorer scorer = one.createWeight(one.rewrite(query), ScoreMode.COMPLETE, 1).scorer(reader.leaves().get(0));
      DocIdSetIterator docs = scorer.iterator();
      float sum = 0;
      for (int doc = docs.nextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = docs.nextDoc()) sum += scorer.score();
      return (int) sum;
    });
  }

  static void again(Path path, DirectoryReader reader, boolean mapped, boolean sorted) throws IOException {
    LeafReader leaf = reader.leaves().get(0).reader();
    FieldType stored = new FieldType(TextField.TYPE_STORED);
    stored.setStoreTermVectors(true);
    stored.setStoreTermVectorPositions(true);
    StoredFields fields = leaf.storedFields();
    NumericDocValues price = leaf.getNumericDocValues("price");
    SortedDocValues brand = leaf.getSortedDocValues("brand");
    FloatVectorValues vectors = leaf.getFloatVectorValues("vector");
    KnnVectorValues.DocIndexIterator places = vectors == null ? null : vectors.iterator();
    int documents = leaf.maxDoc();
    Document[] made = new Document[documents];
    for (int i = 0; i < documents; i++) {
      Document was = fields.document(i), doc = new Document();
      price.advanceExact(i);
      brand.advanceExact(i);
      doc.add(new StringField("id", was.get("id"), Field.Store.YES));
      doc.add(new Field("text", was.get("text"), stored));
      doc.add(new IntPoint("price", (int) price.longValue()));
      doc.add(new NumericDocValuesField("price", price.longValue()));
      doc.add(new SortedDocValuesField("brand", BytesRef.deepCopyOf(brand.lookupOrd(brand.ordValue()))));
      if (places != null) {
        if (places.docID() < i) places.advance(i);
        if (places.docID() == i) doc.add(new KnnFloatVectorField("vector", vectors.vectorValue(places.index()).clone()));
      }
      // in the order in which speed-check.cs adds them too, not in that of an index that is sorted
      made[Integer.parseInt(was.get("id"))] = doc;
    }
    for (String name : new String[] {"index again, first run", "index again", "index again", "index again", "index again"}) {
      Path other = Path.of(path + ".again");
      try (Directory copy = open(other, mapped)) {
        IndexWriterConfig config = new IndexWriterConfig(new StandardAnalyzer());
        config.setOpenMode(IndexWriterConfig.OpenMode.CREATE);
        config.setRAMBufferSizeMB(64);
        config.setMaxBufferedDocs(documents / 8);
        config.setMergeScheduler(new SerialMergeScheduler());
        if (sorted) config.setIndexSort(new Sort(new SortField("price", SortField.Type.INT)));
        System.gc();
        long start = System.nanoTime(), added;
        try (IndexWriter writer = new IndexWriter(copy, config)) {
          Thread[] others = new Thread[threads - 1];
          for (int t = 0; t < others.length; t++) { int from = t + 1; others[t] = new Thread(() -> addSome(writer, made, from)); others[t].start(); }
          addSome(writer, made, 0);
          for (Thread helper : others) try { helper.join(); } catch (InterruptedException e) { throw new IOException(e); }
          int segments;
          try (DirectoryReader written = DirectoryReader.open(writer)) { segments = written.leaves().size(); }
          added = System.nanoTime();
          writer.forceMerge(1);
          report(name + ", per document", (added - start) / 1e3 / documents);
          report(name + ", merge", (System.nanoTime() - added) / 1e3 / documents);
          System.out.println(String.format(java.util.Locale.ROOT, "%-36s%10d segments merged", "", segments));
        }
        for (String file : copy.listAll()) copy.deleteFile(file);
      }
      Files.deleteIfExists(other);
    }
  }

  static void addSome(IndexWriter writer, Document[] made, int from) {
    try { for (int i = from; i < made.length; i += threads) writer.addDocument(made[i]); } catch (IOException e) { throw new UncheckedIOException(e); }
  }

  static void report(String name, double microseconds) {
    results.add(name + "\t" + String.format(java.util.Locale.ROOT, "%.3f", microseconds) + "\t0\t0");
    System.out.println(String.format(java.util.Locale.ROOT, "%-36s%,10.1f us", name, microseconds));
  }

  // warm until the compiler has settled, then the fastest of fifteen rounds
  static void measure(String name, Action action) throws IOException {
    if (only.matcher(name).find() == false) return;
    int sink = 0, calls = 0;
    long start = System.nanoTime();
    while (System.nanoTime() - start < 4_000_000_000L || calls < 200) { sink += action.run(); calls++; }
    start = System.nanoTime();
    sink += action.run();
    int perRound = (int) Math.max(1, 0.08e9 / (System.nanoTime() - start));
    stop = false;
    Thread[] others = new Thread[threads - 1];
    for (int i = 0; i < others.length; i++) { others[i] = new Thread(() -> { try { while (stop == false) action.run(); } catch (IOException e) { throw new UncheckedIOException(e); } }); others[i].start(); }
    double best = Double.MAX_VALUE;
    for (int r = 0; r < 15; r++) {
      start = System.nanoTime();
      for (int i = 0; i < perRound; i++) sink += action.run();
      best = Math.min(best, (System.nanoTime() - start) / 1e3 / perRound);
    }
    stop = true;
    for (Thread helper : others) try { helper.join(); } catch (InterruptedException e) { throw new IOException(e); }
    report(name, best);
    if (sink == Integer.MIN_VALUE) System.out.println();
  }
}
