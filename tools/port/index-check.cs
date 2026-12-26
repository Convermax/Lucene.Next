#!/usr/bin/env dotnet
#:project ../../Lucene/Lucene.csproj
#:project ../../Lucene.Facet/Lucene.Facet.csproj
#:project ../../Lucene.Queries/Lucene.Queries.csproj
#:project ../../Lucene.QueryParser/Lucene.QueryParser.csproj
#:project ../../Lucene.Memory/Lucene.Memory.csproj
#:project ../../Lucene.Highlighter/Lucene.Highlighter.csproj
#:project ../../Lucene.Join/Lucene.Join.csproj
#:project ../../Lucene.Grouping/Lucene.Grouping.csproj
#:project ../../Lucene.Analysis/Lucene.Analysis.csproj
#:project ../../Lucene.Suggest/Lucene.Suggest.csproj

// Compares this library with Java's own Lucene, by the files of an index and by what is found in them. index-check/IndexCheck.java is the same
// program in Java: both write 6,000 made-up documents with every kind of field, once plain, once sorted, compressed and merged into one compound
// file, with deleted documents and updated values; both put everything that an index holds into checksums and ask 33 queries, each in four orders.
// And both let four query parsers take 4,000 random texts apart, half of which are wrong: the queries and the messages have to be the same. And every
// analyzer, tokenizer and filter another 150, of words of all languages.
//
// usage: dotnet index-check.cs write <folder>                          writes the two indexes
//        dotnet index-check.cs read <folder>                           checks them, prints the checksums and the hits
//        dotnet index-check.cs parse                                   what the query parsers make of random texts
//        dotnet index-check.cs texts <folder>                          writes random texts, and the names of all analyzers, tokenizers and filters
//        dotnet index-check.cs tokens <folder>                         what these make of the texts
//        dotnet index-check.cs analyze <file>                          the checksum of the tokens of a file of texts
//        dotnet index-check.cs java <jdk 25> <lucene checkout> <folder>
//             compiles Java's core and lets both write and read. Whatever they find has to be the same in both indexes, whoever reads
//
// The checkout is Java's at the commit we mirror. Only the vectors of one, four and eight bits may differ, in the last digit: how Java adds up
// floats depends on the processor too. So do the files: most are the same to the byte, the rest is listed.

using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Analysis.Standard;
using Lucene.Analysis.TokenAttributes;
using Lucene.Codecs;
using Lucene.Codecs.Lucene104;
using Lucene.Documents;
using Lucene.Facet;
using Lucene.Facet.Ranges;
using Lucene.Facet.SortedSet;
using Lucene.Facet.Taxonomy;
using Lucene.Facet.Taxonomy.Directories;
using Lucene.Index;
using Lucene.Index.Memory;
using Lucene.QueryParsers.Classic;
using Lucene.QueryParsers.ComplexPhrase;
using Lucene.QueryParsers.Flexible.Standard;
using Lucene.Search;
using Lucene.Search.Grouping;
using Lucene.Search.Highlight;
using Lucene.Search.Join;
using Lucene.Search.MatchHighlight;
using Lucene.Search.Suggest;
using Lucene.Search.Suggest.Analyzing;
using Lucene.Search.Suggest.Documents;
using Lucene.Search.UHighlight;
using Lucene.Search.VectorHighlight;
using Lucene.Store;
using Lucene.Support;
using Lucene.Util;
using Lucene.Util.Packed;
using Lucene.Util.Quantization;
using JoinScoreMode = Lucene.Search.Join.ScoreMode;
using LDir = Lucene.Store.Directory;
using IODir = System.IO.Directory;

Console.OutputEncoding = Encoding.UTF8;
switch (args)
{
    case ["write", var folder]: foreach (string kind in new[] { "plain", "sorted" }) Writing.Write(Path.Combine(folder, kind), kind == "sorted"); Writing.WriteFacets(Path.Combine(folder, "facets")); Writing.WriteHighlight(Path.Combine(folder, "highlight")); Writing.WriteJoin(Path.Combine(folder, "join")); Writing.WriteSuggest(Path.Combine(folder, "suggest")); return 0;
    case ["read", var folder]: foreach (string kind in new[] { "plain", "sorted" }) { Console.WriteLine("=== " + kind); Reading.Read(Path.Combine(folder, kind)); } Console.WriteLine("=== facets"); Reading.ReadFacets(Path.Combine(folder, "facets")); Console.WriteLine("=== highlight"); Reading.ReadHighlight(Path.Combine(folder, "highlight")); Console.WriteLine("=== join"); Reading.ReadJoin(Path.Combine(folder, "join")); Console.WriteLine("=== suggest"); Reading.ReadSuggest(Path.Combine(folder, "suggest")); return 0;
    case ["parse"]: Parsing.Parse(); return 0;
    case ["texts", var folder]: Analyzing.Write(folder); return 0;
    case ["tokens", var folder]: Analyzing.Run(folder); return 0;
    case ["analyze", var file]: Reading.Analyze(file); return 0;
    case ["java", var jdk, var lucene, var folder]: return Both.Compare(jdk, lucene, folder);
    default: Console.Error.WriteLine("index-check write | read | parse | texts | tokens | analyze | java"); return 1;
}

// ---- what both languages count alike

sealed class Dice(long seed)
{
    private long x = seed;
    public int Next(int bound) { x = unchecked(x * 6364136223846793005L + 1442695040888963407L); return (int)((x >>> 33) % bound); }
    public long Big() => ((long)Next(1 << 30) << 32 | (uint)Next(1 << 30)) * (Next(2) == 0 ? 1 : -1);
    public byte[] Bytes(int length) { byte[] b = new byte[length]; for (int i = 0; i < length; i++) b[i] = (byte)Next(256); return b; }
    public float[] Floats(int length) { float[] v = new float[length]; for (int i = 0; i < length; i++) v[i] = (Next(256) - 128) / 64f + (i % 3 == 0 ? 0.5f : 0); return v; }

    public static string Word(int n)
    {
        StringBuilder s = new();
        for (int x = n * 7 + 3; x > 0; x /= 13) s.Append("abcdefghiklmn"[x % 13]);
        if (n % 11 == 0) s.Append("\u00e9");
        if (n % 29 == 0) s.Append("\u6f22\u5b57");
        if (n % 53 == 0) s.Append("\ud83d\ude00");
        return s.ToString();
    }
}

sealed class Sum
{
    private ulong h = 0xcbf29ce484222325; private long n;
    private void One(int b) => h = unchecked((h ^ (byte)b) * 0x100000001b3);
    public void Add(int v) { for (int s = 0; s < 32; s += 8) One(v >>> s); n++; }
    public void Add(long v) { for (int s = 0; s < 64; s += 8) One((int)(v >>> s)); n++; }
    public void Add(ReadOnlySpan<byte> b) { Add(b.Length); foreach (byte x in b) One(x); }
    public void Add(BytesRef? b) { if (b == null) Add(-1); else Add(b.Bytes.AsSpan(b.Offset, b.Length)); }
    public void Add(string s) => Add(Encoding.UTF8.GetBytes(s));
    public override string ToString() => $"{n} {h:x}";
}

// ---- what the query parsers make of a text

static class Parsing
{
    private static readonly string[] Pieces =
    [
        "shoes", "running", "a", "title", "price", "10", "2.5", "2,", "2024-01-05", "AND", "OR", "NOT", "TO", "&&", "||", "!", "+", "-", "(", ")", "(", ")", ":", ":", ":", "\"", "\"", "~", "~2", "~0.5", "^", "^2",
        "^x", "[", "]", "{", "}", "*", "?", "boot*", "b?t", "\\", "\\+", "\\", "/", "/ab.*/", "<", "<=", ">", ">=", "=", "@", "@2", "fn:ordered(", "fn:", "w", "3w", "2n", ",", "or(", "and(", " ", " ", " ", " ", " ", " ", "\t", "\u00e9",
        "\u65e5\u672c", "'", "."
    ];

    private static readonly string[] Clauses =
    [
        "title:shoes", "+price:[10 TO 50]", "\"running shoes\"~2", "(a OR title:b*)^2", "-x", "price:{* TO 5}", "f:(a b)", "wo~", "word", "\"word\"", "\"wor\"*", "day:[2024-01-05 TO 2024-02-01]", "a 3w \"b c\"", "and(a, b*)"
    ];

    public static void Parse()
    {
        Dice dice = new(5); using StandardAnalyzer analyzer = new();
        for (int i = 0; i < 4000; i++)
        {
            StringBuilder made = new();
            for (int k = 1 + dice.Next(dice.Next(2) == 0 ? 4 : 9); k > 0; k--)
            {
                made.Append(dice.Next(2) == 0 ? Pieces[dice.Next(Pieces.Length)] : Clauses[dice.Next(Clauses.Length)]);
                if (dice.Next(3) > 0) made.Append(' ');
            }

            string text = made.ToString();
            Outcome("classic", text, () => new QueryParser("text", analyzer) { Locale = Locale.Root }.Parse(text));
            Outcome("flexible", text, () => new StandardQueryParser(analyzer) { Locale = Locale.Root }.Parse(text, "text"));
            Outcome("complex", text, () => new ComplexPhraseQueryParser("text", analyzer) { Locale = Locale.Root }.Parse(text));
            Outcome("surround", text, () => Lucene.QueryParsers.Surround.Parser.QueryParser.Parse(text));
        }
    }

    // Which exception it is when something else goes wrong differs between the languages
    private static void Outcome(string parser, string text, Func<object> parse)
    {
        string outcome;
        try { outcome = parse().ToString()!; }
        catch (Exception e) { outcome = e.GetType().Name.EndsWith("ParseException") ? "! " + e.Message : "another exception"; }
        Console.WriteLine($"{parser} [{text}] {outcome}".Replace("\r", "").Replace("\n", "\\n"));
    }
}

// ---- what every analyzer, tokenizer and filter makes of the same texts

static class Analyzing
{
    private static readonly string[] Odd =
    [
        "12", "3.14", "1,000", "WiFi", "wi-fi", "O'Neil's", "l'avion", "foo@bar.com", "http://x.org/a?b=c", "U.S.A.", "C++", "#tag", "a_b", "don't", "日本語", "東京タワー", "ｶﾞｷﾞ", "カタカナ", "한국어", "ไทย", "😀",
        "👩‍👩‍👧", "é", "e\u0301", "ﬁ", "ß", "İstanbul", "ıI", "ǅ", "\u200b", "\u00ad", "“q”", "—", "½", "①", "Ⅷ", "\u0640", "\ud83d\ude00x", "ﷺ", "<b>x</b>", "&amp;", "&eacute;t&eacute;", "<!-- c -->", "x²", "٣٤", "१२"
    ];

    // Whatever cannot be made without settings. Classes like \w are left out of the patterns: they mean more in .NET
    private const string WithSettings = """
        filter edgeNGram minGramSize=1 maxGramSize=4
        filter edgeNGram minGramSize=2 maxGramSize=3 preserveOriginal=true
        filter nGram minGramSize=2 maxGramSize=3
        filter length min=2 max=6
        filter codepointCount min=1 max=5
        filter patternReplace pattern=[aeiou]+ replacement=_
        filter patternReplace pattern=([a-z])([a-z]) replacement=$2$1 replace=first
        filter patternCaptureGroup pattern=(\p{Lu}+) preserve_original=false
        filter limitTokenCount maxTokenCount=3
        filter limitTokenOffset maxStartOffset=12
        filter limitTokenPosition maxTokenPosition=4
        filter numericPayload payload=24 typeMatch=word
        filter delimitedPayload encoder=identity delimiter=e
        filter wordDelimiterGraph generateWordParts=1 catenateAll=1 preserveOriginal=1 splitOnCaseChange=0 stemEnglishPossessive=0
        filter wordDelimiterGraph generateWordParts=0 catenateWords=1 catenateNumbers=1 splitOnNumerics=0
        filter wordDelimiter generateWordParts=1 catenateAll=1 preserveOriginal=1 generateNumberParts=0
        filter capitalization onlyFirstWord=false keep=a
        filter asciiFolding preserveOriginal=true
        filter shingle minShingleSize=2 maxShingleSize=3 outputUnigrams=false
        filter shingle maxShingleSize=2 tokenSeparator= fillerToken=X
        filter dateRecognizer datePattern=M/d/yyyy locale=en-US
        filter cjkBigram outputUnigrams=true han=true
        filter fingerprint maxOutputTokenSize=50 separator=+
        filter minHash hashCount=2 bucketCount=4 hashSetSize=1
        tokenizer pattern pattern=\s+
        tokenizer simplePattern pattern=[a-z]+
        tokenizer simplePatternSplit pattern=[\s.]+
        tokenizer edgeNGram minGramSize=1 maxGramSize=5
        tokenizer nGram minGramSize=2 maxGramSize=3
        tokenizer standard maxTokenLength=4
        tokenizer whitespace rule=unicode maxTokenLen=6
        tokenizer keyword maxTokenLen=10
        tokenizer letter maxTokenLen=5
        tokenizer pathHierarchy delimiter=e replace=X skip=1
        tokenizer pathHierarchy delimiter=. reverse=true
        tokenizer uax29UrlEmail maxTokenLength=8
        char patternReplace pattern=[aeiou] replacement=
        char htmlStrip escapedTags=b
        """;

    public static void Write(string folder)
    {
        System.Reflection.Assembly analysis = typeof(LowerCaseFilterFactory).Assembly; Dice dice = new(11); IODir.CreateDirectory(folder);
        string[] words = [.. analysis.GetManifestResourceNames().Where(name => name.Contains("stop")).SelectMany(name => new StreamReader(analysis.GetManifestResourceStream(name)!).ReadToEnd().Split('\n'))
            .SelectMany(line => line.Split('|', '#')[0].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Where(word => word.Length > 1).Distinct().Order(StringComparer.Ordinal)];
        string Word()
        {
            string word = words[dice.Next(words.Length)];
            return dice.Next(8) switch { 0 => word + words[dice.Next(words.Length)], 1 => word[..(1 + dice.Next(word.Length))], 2 => char.ToUpperInvariant(word[0]) + word[1..], 3 => word.ToUpperInvariant(), 4 => Odd[dice.Next(Odd.Length)], 5 => word + word[dice.Next(word.Length)..], _ => word };
        }

        StringBuilder texts = new();
        for (int i = 0; i < 150; i++)
        {
            string between = dice.Next(12) == 0 ? "," : " ";
            for (int k = 1 + dice.Next(13); k > 0; k--) texts.Append(Word()).Append(dice.Next(9) == 0 ? ".,;:!?)('\"-/"[dice.Next(12)].ToString() : "").Append(k > 1 ? between : "\n");
        }

        File.WriteAllText(Path.Combine(folder, "texts.txt"), texts.ToString());
        IEnumerable<string> analyzers = new[] { typeof(StandardAnalyzer).Assembly, analysis }.SelectMany(assembly => assembly.GetTypes()).Where(type => type.IsPublic && !type.IsAbstract && type.IsSubclassOf(typeof(Analyzer)) && type.GetConstructor([]) != null && type.Name != "ThaiAnalyzer")
            .Select(type => $"analyzer {type.Namespace!["Lucene.Analysis.".Length..].ToLowerInvariant()}.{type.Name}").Order(StringComparer.Ordinal);
        IEnumerable<string> stemmers = typeof(Snowball.SnowballStemmer).Assembly.GetTypes().Where(type => type.IsPublic && !type.IsAbstract && type.Name.EndsWith("Stemmer")).Select(type => "filter snowballPorter language=" + type.Name[..^"Stemmer".Length]).Order(StringComparer.Ordinal);
        // the Thai ones need a dictionary of the JDK
        File.WriteAllLines(Path.Combine(folder, "names.txt"), [.. analyzers, .. TokenizerFactory.AvailableTokenizers.Where(name => name != "thai").Order(StringComparer.Ordinal).Select(name => "tokenizer " + name),
            .. TokenFilterFactory.AvailableTokenFilters.Order(StringComparer.Ordinal).Select(name => "filter " + name), .. CharFilterFactory.AvailableCharFilters.Order(StringComparer.Ordinal).Select(name => "char " + name),
            .. stemmers, .. WithSettings.Split('\n', StringSplitOptions.TrimEntries)]);
    }

    public static void Run(string folder)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        string[] texts = File.ReadAllText(Path.Combine(folder, "texts.txt")).TrimEnd('\n').Split('\n'); using StreamWriter output = new(Console.OpenStandardOutput());
        foreach (string line in File.ReadAllLines(Path.Combine(folder, "names.txt")))
        {
            Analyzer analyzer;
            try { analyzer = Make(line.Split(' ')); } catch (Exception) { output.Write(line + ": cannot be made\n"); continue; }
            for (int i = 0; i < texts.Length; i++) output.Write($"{line}: {i}{Tokens(analyzer, texts[i])}\n");
        }
    }

    private static Analyzer Make(string[] parts)
    {
        Dictionary<string, string> settings = parts[2..].ToDictionary(s => s[..s.IndexOf('=')], s => s[(s.IndexOf('=') + 1)..]);
        T Informed<T>(T factory) { if (factory is IResourceLoaderAware aware) aware.Inform(new ClasspathResourceLoader(typeof(LowerCaseFilterFactory).Assembly)); return factory; }
        switch (parts[0])
        {
            case "analyzer": return (Analyzer)Activator.CreateInstance(new[] { typeof(StandardAnalyzer).Assembly, typeof(LowerCaseFilterFactory).Assembly }.SelectMany(a => a.GetTypes()).First(type => type.IsPublic && type.Name == parts[1].Split('.')[^1]))!;
            case "tokenizer": TokenizerFactory tokenizer = Informed(TokenizerFactory.ForName(parts[1], settings)); return new Chain(null, () => new(tokenizer.Create()));
            case "filter": TokenFilterFactory filter = Informed(TokenFilterFactory.ForName(parts[1], settings)); return new Chain(null, () => { WhitespaceTokenizer source = new(); return new(source, filter.Create(source)); });
            default: CharFilterFactory chars = Informed(CharFilterFactory.ForName(parts[1], settings)); return new Chain(chars.Create, () => new(new WhitespaceTokenizer()));
        }
    }

    private static string Tokens(Analyzer analyzer, string text)
    {
        StringBuilder s = new();
        try
        {
            using TokenStream stream = analyzer.GetTokenStream("f", new StringReader(text));
            var term = stream.AddAttribute<ICharTermAttribute>(); var offset = stream.AddAttribute<IOffsetAttribute>(); var gap = stream.AddAttribute<IPositionIncrementAttribute>(); var length = stream.AddAttribute<IPositionLengthAttribute>();
            var type = stream.AddAttribute<ITypeAttribute>(); var flags = stream.AddAttribute<IFlagsAttribute>(); var payload = stream.AddAttribute<IPayloadAttribute>(); stream.Reset();
            while (stream.IncrementToken()) s.Append($" {term.Span}/{offset.StartOffset}-{offset.EndOffset}/{gap.PositionIncrement}/{length.PositionLength}/{type.Type}/{flags.Flags}/{payload.Payload}");
            stream.End(); s.Append($" end {offset.EndOffset}/{gap.PositionIncrement}");
        }
        catch (Exception) { s.Append(" an exception"); }
        return string.Concat(s.ToString().Select(c => c is < ' ' or > '~' ? $"\\u{(int)c:x4}" : c.ToString()));
    }

    private sealed class Chain(Func<TextReader, TextReader>? chars, Func<Analyzer.TokenStreamComponents> make) : Analyzer
    {
        protected override TextReader InitReader(string fieldName, TextReader reader) => chars == null ? reader : chars(reader);
        public override TokenStreamComponents CreateComponents(string fieldName) => make();
    }
}

// ---- writing

sealed class Words : TokenStream
{
    private readonly ICharTermAttribute term; private readonly IPositionIncrementAttribute gap; private readonly IOffsetAttribute offset; private readonly IPayloadAttribute payload;
    private readonly string[] words; private int i, at;
    public Words(string[] words)
    {
        this.words = words; term = AddAttribute<ICharTermAttribute>(); gap = AddAttribute<IPositionIncrementAttribute>();
        offset = AddAttribute<IOffsetAttribute>(); payload = AddAttribute<IPayloadAttribute>();
    }

    public override bool IncrementToken()
    {
        if (i == words.Length) return false;
        ClearAttributes();
        string w = words[i];
        term.Append(w);
        offset.SetOffset(at, at + w.Length);
        at += w.Length + 1;
        gap.PositionIncrement = i % 11 == 10 ? 3 : 1;
        if (i % 3 == 0) payload.Payload = new BytesRef([(byte)i, (byte)w.Length]);
        i++;
        return true;
    }

    public override void Reset() => i = at = 0;
}

static class Writing
{
    private const int Documents = 6000, Vocabulary = 3000;

    private static FieldType Type(IndexOptions options, bool stored, bool vectors, bool tokenized)
    {
        FieldType t = new() { IndexOptions = options, IsStored = stored, IsTokenized = tokenized, OmitNorms = !tokenized, StoreTermVectors = vectors, StoreTermVectorPositions = vectors, StoreTermVectorOffsets = vectors, StoreTermVectorPayloads = vectors };
        t.Freeze();
        return t;
    }

    private static readonly FieldType Full = Type(IndexOptions.DocsAndFreqsAndPositionsAndOffsets, false, true, true), Title = Type(IndexOptions.DocsAndFreqs, true, false, true),
        Body = Type(IndexOptions.DocsAndFreqsAndPositions, false, false, true), Tag = Type(IndexOptions.Docs, true, false, false);

    private static Document Document(int i, Dice d)
    {
        Document doc = new();
        doc.Add(new StringField("id", $"{i}", Field.Store.Yes));
        string[] words = new string[1 + d.Next(i % 97 == 0 ? 3000 : 40)];
        for (int k = 0; k < words.Length; k++) words[k] = Dice.Word((int)((long)d.Next(Vocabulary) * d.Next(Vocabulary) / Vocabulary));
        doc.Add(new Field("text", new Words(words), Full));
        doc.Add(new Field("title", string.Join(" ", words.Take(6)), Title));
        if (i % 3 != 0) doc.Add(new Field("body", string.Join(", ", words), Body));
        doc.Add(new Field("tag", Dice.Word(d.Next(20)), Tag));
        if (d.Next(4) == 0) doc.Add(new Field("tag", Dice.Word(20 + d.Next(200)), Tag));

        if (d.Next(3) > 0) doc.Add(new StoredField("s-int", d.Next(1 << 30) - (1 << 29)));
        doc.Add(new StoredField("s-long", d.Next(2) == 0 ? d.Big() : d.Next(1 << 20) * 3_600_000L));
        doc.Add(new StoredField("s-float", d.Next(2) == 0 ? d.Next(200) - 100 : d.Next(1 << 24) / 1024f));
        doc.Add(new StoredField("s-double", d.Next(2) == 0 ? d.Next(200) - 100 : d.Next(1 << 30) / 4096d));
        doc.Add(new StoredField("s-bytes", d.Bytes(d.Next(30))));

        doc.Add(new NumericDocValuesField("n-all", d.Big()));
        doc.Add(new NumericDocValuesField("n-few", new[] { -5, 1, 77, 1 << 20, 1L << 40 }[d.Next(5)]));
        doc.Add(new NumericDocValuesField("n-gcd", 1000L * d.Next(5000) - 7));
        doc.Add(new NumericDocValuesField("n-same", 42));
        if (i % 7 == 0) doc.Add(new NumericDocValuesField("n-sparse", d.Next(1000)));
        doc.Add(NumericDocValuesField.IndexedField("n-skip", i / 10 + d.Next(5)));
        doc.Add(new BinaryDocValuesField("b-any", new BytesRef(d.Bytes(d.Next(20)))));
        doc.Add(new BinaryDocValuesField("b-fixed", new BytesRef(d.Bytes(8))));
        doc.Add(new SortedDocValuesField("o-few", new BytesRef(Dice.Word(d.Next(12)))));
        if (d.Next(5) > 0) doc.Add(new SortedDocValuesField("o-many", new BytesRef(Dice.Word(d.Next(Vocabulary)))));
        for (int k = d.Next(5); k > 0; k--) doc.Add(new SortedSetDocValuesField("set", new BytesRef(Dice.Word(d.Next(300)))));
        for (int k = d.Next(4); k > 0; k--) doc.Add(new SortedNumericDocValuesField("nums", d.Next(100000) - 50000));

        doc.Add(new IntPoint("p-int", d.Next(2000) - 1000));
        doc.Add(new LongPoint("p-long", d.Big(), d.Next(50)));
        if (i % 4 != 0) doc.Add(new FloatPoint("p-float", d.Next(1 << 20) / 256f));
        doc.Add(new DoublePoint("p-double", d.Next(100), d.Next(1 << 28) / 1024d, -d.Next(9)));

        if (i % 5 != 0) doc.Add(new KnnByteVectorField("v-byte", d.Bytes(24), VectorSimilarityFunction.Euclidean));
        doc.Add(new KnnFloatVectorField("v-float", d.Floats(16), VectorSimilarityFunction.Euclidean));
        if (i % 2 == 0) doc.Add(new KnnFloatVectorField("v-8", d.Floats(40), VectorSimilarityFunction.Euclidean));
        if (i % 2 == 0) doc.Add(new KnnFloatVectorField("v-4", d.Floats(41), VectorSimilarityFunction.MaximumInnerProduct));
        if (i % 2 == 0) doc.Add(new KnnFloatVectorField("v-1", d.Floats(64), VectorSimilarityFunction.Cosine));
        return doc;
    }

    private sealed class PerField(Lucene104Codec.Mode mode) : Lucene104Codec(mode)
    {
        private readonly KnnVectorsFormat eight = new Lucene104HnswScalarQuantizedVectorsFormat(ScalarEncoding.UnsignedByte, 16, 100), four = new Lucene104HnswScalarQuantizedVectorsFormat(ScalarEncoding.PackedNibble, 16, 100),
            one = new Lucene104HnswScalarQuantizedVectorsFormat(ScalarEncoding.SingleBitQueryNibble, 16, 100);
        public override KnnVectorsFormat GetKnnVectorsFormatForField(string field) => field switch { "v-8" => eight, "v-4" => four, "v-1" => one, _ => base.GetKnnVectorsFormatForField(field) };
    }

    private static IndexWriter Writer(LDir dir, bool sorted)
    {
        IndexWriterConfig c = new(new StandardAnalyzer());
        c.MaxBufferedDocs = 512;
        c.RAMBufferSizeMB = IndexWriterConfig.DisableAutoFlush;
        c.MergePolicy = new LogDocMergePolicy { MergeFactor = 5 };
        c.UseCompoundFile = sorted;
        c.MergeScheduler = new SerialMergeScheduler();
        if (sorted) c.IndexSort = new Sort(new SortField("n-few", SortFieldType.Long), new SortField("o-few", SortFieldType.String, true), new SortField("n-skip", SortFieldType.Long));
        c.Codec = new PerField(sorted ? Lucene104Codec.Mode.BestCompression : Lucene104Codec.Mode.BestSpeed);
        c.Codec.CompoundFormat.ShouldUseCompoundFile = sorted;
        return new IndexWriter(dir, c);
    }

    public static void Write(string path, bool sorted)
    {
        Dice d = new(sorted ? 11 : 7);
        using LDir dir = FSDirectory.Open(new DirectoryInfo(path));
        using IndexWriter w = Writer(dir, sorted);
        for (int i = 0; i < Documents; i++)
        {
            w.AddDocument(Document(i, d));
            if (i == Documents * 2 / 3) w.Commit();
        }

        for (int i = 0; i < Documents; i += 17) w.DeleteDocuments(new Term("id", $"{i}"));
        w.Commit();
        for (int i = 5; i < Documents; i += 23) w.UpdateNumericDocValue(new Term("id", $"{i}"), "n-all", i * 3L);
        for (int i = 6; i < Documents; i += 29) w.UpdateBinaryDocValue(new Term("id", $"{i}"), "b-any", new BytesRef(Dice.Word(i)));
        w.Commit();
        if (sorted) w.ForceMerge(1);
    }

    internal static FacetsConfig FacetsConfig()
    {
        FacetsConfig config = new();
        config.SetHierarchical("cat", true);
        config.SetMultiValued("cat", true);
        config.SetRequireDimCount("cat", true);
        config.SetHierarchical("ssdv_cat", true);
        config.SetMultiValued("ssdv_cat", true);
        config.SetIndexFieldName("ssdv_cat", "$facets.ssdv");
        config.SetIndexFieldName("ssdv_brand", "$facets.ssdv");
        config.SetMultiValued("int_assoc", true);
        config.SetIndexFieldName("int_assoc", "$facets.int");
        config.SetMultiValued("float_assoc", true);
        config.SetIndexFieldName("float_assoc", "$facets.float");
        return config;
    }

    public static void WriteFacets(string path)
    {
        FacetsConfig config = FacetsConfig();
        Dice d = new(13);
        using LDir indexDir = FSDirectory.Open(new DirectoryInfo(Path.Combine(path, "index")));
        using LDir taxoDir = FSDirectory.Open(new DirectoryInfo(Path.Combine(path, "taxo")));
        using IndexWriter w = Writer(indexDir, false);
        using DirectoryTaxonomyWriter tw = new(taxoDir, OpenMode.Create);
        for (int i = 0; i < 2000; i++)
        {
            Document doc = new();
            doc.Add(new StringField("id", $"{i}", Field.Store.Yes));
            string[] words = new string[1 + d.Next(12)];
            for (int k = 0; k < words.Length; k++) words[k] = Dice.Word(d.Next(200));
            doc.Add(new TextField("text", string.Join(" ", words), Field.Store.No));
            string brand = "b" + d.Next(15), c1 = "c" + d.Next(5), c2 = "s" + d.Next(10);
            doc.Add(new FacetField("brand", brand));
            doc.Add(new FacetField("cat", c1, c2));
            if (d.Next(3) == 0) doc.Add(new FacetField("cat", "c" + d.Next(5), "s" + d.Next(10)));
            doc.Add(new SortedSetDocValuesFacetField("ssdv_brand", brand));
            doc.Add(new SortedSetDocValuesFacetField("ssdv_cat", c1, c2));
            if (d.Next(3) == 0) doc.Add(new SortedSetDocValuesFacetField("ssdv_cat", "c" + d.Next(5), "s" + d.Next(10)));
            doc.Add(new NumericDocValuesField("price", d.Next(10000)));
            doc.Add(new DoubleDocValuesField("rating", d.Next(100) / 4.0));
            doc.Add(new IntAssociationFacetField(1 + d.Next(10), "int_assoc", "a" + d.Next(8)));
            if (d.Next(2) == 0) doc.Add(new IntAssociationFacetField(1 + d.Next(10), "int_assoc", "a" + d.Next(8)));
            doc.Add(new FloatAssociationFacetField((1 + d.Next(40)) / 4f, "float_assoc", "f" + d.Next(8)));
            if (d.Next(2) == 0) doc.Add(new FloatAssociationFacetField((1 + d.Next(40)) / 4f, "float_assoc", "f" + d.Next(8)));
            w.AddDocument(config.Build(tw, doc));
            if (i == 1000) { tw.Commit(); w.Commit(); }
        }

        for (int i = 0; i < 2000; i += 17) w.DeleteDocuments(new Term("id", $"{i}"));
        tw.Commit();
        w.Commit();
    }

    public static void WriteHighlight(string path)
    {
        string[] fixedTexts =
        [
            "Dr. Smith tested Apache Lucene at 3.14 p.m. today. Fast search engines highlight each matching passage accurately, e.g. with UnifiedHighlighter!",
            "In der gro\u00dfen Stra\u00dfe pr\u00fcft man das Caf\u00e9 und die Suche. Eine schnelle Suchmaschine liefert gute Ergebnisse mit pr\u00e4zisen Treffern.",
            "L'algorithme de recherche rapide trouve chaque document au caf\u00e9. Lucene propose un surligneur performant pour les requ\u00eates complexes.",
            "\u65e5\u672c\u8a9e\u306e\u691c\u7d22\u30a8\u30f3\u30b8\u30f3\u3002\u9ad8\u901f\u306a\u30cf\u30a4\u30e9\u30a4\u30c8\u3002",
        ];
        FieldType withOffsets = new(TextField.TypeStored) { IndexOptions = IndexOptions.DocsAndFreqsAndPositionsAndOffsets };
        withOffsets.Freeze();
        FieldType withTv = new(TextField.TypeStored) { StoreTermVectors = true, StoreTermVectorPositions = true, StoreTermVectorOffsets = true };
        withTv.Freeze();
        string[] vocab = ["lucene", "fast", "search", "engine", "highlight", "highlighter", "document", "query", "passage", "vector"];
        Dice d = new(17);
        using LDir dir = FSDirectory.Open(new DirectoryInfo(path));
        using IndexWriter w = Writer(dir, false);
        for (int i = 0; i < 30; i++)
        {
            string text;
            if (i < fixedTexts.Length)
            {
                text = fixedTexts[i];
            }
            else
            {
                List<string> sentences = [];
                for (int s = 0, count = 3 + d.Next(5); s < count; s++)
                {
                    int len = 5 + d.Next(6);
                    string[] words = new string[len];
                    for (int k = 0; k < len; k++) words[k] = d.Next(2) == 0 ? vocab[d.Next(vocab.Length)] : Dice.Word(d.Next(200));
                    words[0] = char.ToUpperInvariant(words[0][0]) + words[0][1..]; // a sentence begins with a capital
                    sentences.Add(string.Join(" ", words));
                }

                text = string.Join(". ", sentences) + ".";
            }

            Document doc = new();
            doc.Add(new StringField("id", $"{i}", Field.Store.Yes));
            doc.Add(new TextField("body", text, Field.Store.Yes));
            doc.Add(new Field("body_offsets", text, withOffsets));
            doc.Add(new Field("body_tv", text, withTv));
            if (i % 5 == 0)
            {
                string second = "Second value for fast search engine highlight document query.";
                doc.Add(new TextField("body", second, Field.Store.Yes));
                doc.Add(new Field("body_offsets", second, withOffsets));
                doc.Add(new Field("body_tv", second, withTv));
            }

            w.AddDocument(doc);
            if (i == 15) w.Commit();
        }

        for (int i = 0; i < 30; i += 11) w.DeleteDocuments(new Term("id", $"{i}"));
        w.Commit();
    }

    private static List<Document> JoinBlock(int i, Dice d, int tagSeed = 0)
    {
        int childCount = 1 + d.Next(6);
        string[] colors = ["red", "blue", "green", "black", "white"];
        string[] words = ["alpha", "beta", "gamma", "delta", "epsilon", "zeta"];
        string key = "k" + (i % 40);
        List<Document> block = new(childCount + 1);
        for (int c = 0; c < childCount; c++)
        {
            Document child = new();
            string color = colors[d.Next(colors.Length)];
            int size = 1 + d.Next(50);
            child.Add(new StringField("type", "child", Field.Store.No));
            child.Add(new StringField("block_id", $"{i}", Field.Store.No));
            child.Add(new StringField("color", color, Field.Store.No));
            child.Add(new SortedDocValuesField("color", new BytesRef(color)));
            child.Add(new IntPoint("size", size));
            child.Add(new NumericDocValuesField("size", size));
            child.Add(new TextField("text", words[d.Next(words.Length)] + " " + words[d.Next(words.Length)], Field.Store.No));
            child.Add(new StringField("join_key", key, Field.Store.No));
            child.Add(new SortedDocValuesField("join_key", new BytesRef(key)));
            block.Add(child);
        }

        Document parent = new();
        parent.Add(new StringField("type", "parent", Field.Store.No));
        parent.Add(new StringField("block_id", $"{i}", Field.Store.No));
        parent.Add(new StringField("id", $"{i + tagSeed}", Field.Store.Yes));
        if (i % 13 != 0)
        {
            string brand = "brand" + d.Next(10);
            parent.Add(new StringField("brand", brand, Field.Store.No));
            parent.Add(new SortedDocValuesField("brand", new BytesRef(brand)));
        }

        string category = "cat" + d.Next(8);
        parent.Add(new StringField("category", category, Field.Store.No));
        parent.Add(new SortedDocValuesField("category", new BytesRef(category)));
        int price = 10 + d.Next(500);
        parent.Add(new IntPoint("price", price));
        parent.Add(new NumericDocValuesField("price", price));
        parent.Add(new TextField("text", words[d.Next(words.Length)], Field.Store.No));
        parent.Add(new StringField("join_key", key, Field.Store.No));
        parent.Add(new SortedDocValuesField("join_key", new BytesRef(key)));
        block.Add(parent);
        return block;
    }

    public static void WriteJoin(string path)
    {
        Dice d = new(23);
        using LDir dir = FSDirectory.Open(new DirectoryInfo(path));
        using IndexWriter w = Writer(dir, false);
        for (int i = 0; i < 200; i++)
        {
            w.AddDocuments(JoinBlock(i, d));
            if (i == 99) w.Commit();
        }

        w.Commit();
        for (int i = 10; i < 200; i += 37) w.DeleteDocuments(new Term("block_id", $"{i}"));
        for (int i = 15; i < 180; i += 41) w.UpdateDocuments(new Term("block_id", $"{i}"), JoinBlock(i, d, 1000));
        w.Commit();
    }

    internal static readonly string[] SuggestWords = ["alpha", "alpine", "amber", "anchor", "apple", "apricot", "arrow", "aspen", "atlas", "azure", "beacon", "berry", "birch", "bison", "bloom", "cedar"];
    internal static readonly string[] SuggestContexts = ["books", "games", "music", "news", "sports"];

    private sealed class SuggestCodec : Lucene104Codec
    {
        private readonly PostingsFormat completion = new Completion104PostingsFormat();
        public override PostingsFormat GetPostingsFormatForField(string field) =>
            field is "suggest" or "ctx_suggest" ? completion : base.GetPostingsFormatForField(field);
    }

    internal sealed record SuggestItem(string Text, long Weight, BytesRef Payload, HashSet<BytesRef>? Contexts);

    private sealed class SuggestItems(List<SuggestItem> items, bool hasPayloads, bool hasContexts) : IInputIterator
    {
        private int index = -1;
        public BytesRef Next() => ++index < items.Count ? new BytesRef(items[index].Text) : null!;
        public long Weight() => items[index].Weight;
        public BytesRef Payload() => items[index].Payload;
        public bool HasPayloads() => hasPayloads;
        public HashSet<BytesRef>? Contexts() => items[index].Contexts;
        public bool HasContexts() => hasContexts;
    }

    public static void WriteSuggest(string path)
    {
        IODir.CreateDirectory(path);
        Dice d = new(29);
        Analyzer analyzer = new CompletionAnalyzer(new StandardAnalyzer());
        string indexPath = Path.Combine(path, "index");
        using (LDir dir = FSDirectory.Open(new DirectoryInfo(indexPath)))
        {
            IndexWriterConfig cfg = new(analyzer)
            {
                MaxBufferedDocs = 512,
                RAMBufferSizeMB = IndexWriterConfig.DisableAutoFlush,
                MergePolicy = new LogDocMergePolicy { MergeFactor = 5 },
                UseCompoundFile = false,
                MergeScheduler = new SerialMergeScheduler(),
                Codec = new SuggestCodec(),
            };
            using IndexWriter w = new(dir, cfg);
            for (int i = 0; i < 200; i++)
            {
                Document doc = new();
                doc.Add(new StringField("id", $"{i}", Field.Store.Yes));
                doc.Add(new StringField("category", "cat" + (i % 5), Field.Store.No));
                int nPhrases = 1 + d.Next(2);
                for (int p = 0; p < nPhrases; p++)
                {
                    string phrase = SuggestWords[d.Next(SuggestWords.Length)] + " " + SuggestWords[d.Next(SuggestWords.Length)];
                    int weight = 10 + d.Next(500);
                    doc.Add(new SuggestField("suggest", phrase, weight));
                    string c1 = SuggestContexts[d.Next(SuggestContexts.Length)];
                    string c2 = SuggestContexts[d.Next(SuggestContexts.Length)];
                    doc.Add(new ContextSuggestField("ctx_suggest", phrase, weight, c1, c2));
                }

                w.AddDocument(doc);
                if (i == 99) w.Commit();
            }

            w.Commit();
            for (int i = 0; i < 200; i += 19) w.DeleteDocuments(new Term("id", $"{i}"));
            w.Commit();
        }

        List<SuggestItem> items = [];
        for (int i = 0; i < 60; i++)
        {
            string phrase = SuggestWords[d.Next(SuggestWords.Length)] + " " + SuggestWords[d.Next(SuggestWords.Length)];
            long weight = 5 + d.Next(200);
            BytesRef payload = new("p" + i);
            HashSet<BytesRef> ctxs = [new BytesRef(SuggestContexts[d.Next(SuggestContexts.Length)])];
            if (d.Next(2) == 0) ctxs.Add(new BytesRef(SuggestContexts[d.Next(SuggestContexts.Length)]));
            items.Add(new SuggestItem(phrase, weight, payload, ctxs));
        }

        string tempPath = Path.Combine(path, "tmp");
        using (LDir tmp = FSDirectory.Open(new DirectoryInfo(tempPath)))
        {
            AnalyzingSuggester analyzing = new(tmp, "an", new StandardAnalyzer());
            analyzing.Build(new SuggestItems(items, true, false));
            using FileStream fs = File.Create(Path.Combine(path, "analyzing.bin"));
            analyzing.Store(fs);
        }

        IODir.Delete(tempPath, true);

        string infixPath = Path.Combine(path, "infix");
        using (AnalyzingInfixSuggester infix = new(FSDirectory.Open(new DirectoryInfo(infixPath)), new StandardAnalyzer(), new StandardAnalyzer(), 3, true))
        {
            infix.Build(new SuggestItems(items, true, true));
        }
    }
}

// ---- reading

static class Reading
{
    private const int End = DocIdSetIterator.NoMoreDocs, Vocabulary = 3000;

    public static void Read(string path)
    {
        using LDir dir = FSDirectory.Open(new DirectoryInfo(path)); using DirectoryReader reader = DirectoryReader.Open(dir);
        using (CheckIndex check = new(dir)) Console.WriteLine("clean " + (check.DoCheckIndex().Clean ? "true" : "false"));
        foreach (LeafReaderContext leaf in reader.Leaves) Dump(leaf.Reader);
        Ask(reader);
    }

    private static string Java(bool b) => b ? "true" : "false";

    private static void Dump(LeafReader r)
    {
        Console.WriteLine($"--- segment: {r.MaxDoc} documents, {r.NumDocs} alive, sorted by {r.MetaData.Sort?.ToString() ?? "null"}");
        Sum alive = new(); if (r.LiveDocs is { } live) for (int i = 0; i < live.Length; i++) alive.Add(live.Get(i) ? 1 : 0);
        Console.WriteLine("alive " + alive);
        foreach (FieldInfo f in r.FieldInfos)
        {
            Console.WriteLine($"field {f.Number} {f.Name} {f.IndexOptions.Name()} {f.DocValuesType.Name()} {f.DocValuesSkipIndexType.Name()} {f.PointDimensionCount}/{f.PointIndexDimensionCount}/{f.PointNumBytes}"
                + $" {f.VectorDimension} {f.VectorEncoding.Name()} {f.VectorSimilarityFunction.Name()} {Java(f.OmitsNorms)} {Java(f.HasPayloads)} {Java(f.HasTermVectors)} {f.DocValuesGen}");
            Postings(r, f); DocValues(r, f); Points(r, f); Vectors(r, f);
        }

        Sum stored = new(); StoredFields fields = r.GetStoredFields();
        for (int doc = 0; doc < r.MaxDoc; doc++)
        {
            foreach (IIndexableField f in fields.GetDocument(doc))
            {
                stored.Add(f.Name);
                switch (f.StoredValue.Type)
                {
                    case StoredValueType.Integer: stored.Add(f.StoredValue.IntValue); break;
                    case StoredValueType.Long: stored.Add(f.StoredValue.LongValue); break;
                    case StoredValueType.Float: stored.Add(BitConverter.SingleToInt32Bits(f.StoredValue.FloatValue)); break;
                    case StoredValueType.Double: stored.Add(BitConverter.DoubleToInt64Bits(f.StoredValue.DoubleValue)); break;
                    case StoredValueType.Binary: stored.Add(f.BinaryValue); break;
                    default: stored.Add(f.StringValue); break;
                }
            }
        }

        Console.WriteLine("stored " + stored);
        Sum vectors = new(); TermVectors all = r.GetTermVectors();
        for (int doc = 0; doc < r.MaxDoc; doc++)
        {
            Fields one = all.Get(doc);
            if (one == null) { vectors.Add(-1); continue; }
            foreach (string name in one) { vectors.Add(name); All(one.GetTerms(name), vectors); }
        }

        Console.WriteLine("term vectors " + vectors);
    }

    private static void All(Terms terms, Sum sum)
    {
        TermsEnum t = terms.GetIterator(); PostingsEnum? p = null;
        for (BytesRef term = t.Next(); term != null; term = t.Next())
        {
            sum.Add(term); sum.Add(t.DocFreq); sum.Add(t.TotalTermFreq);
            p = t.GetPostings(p, PostingsEnum.All);
            for (int doc = p.NextDoc(); doc != End; doc = p.NextDoc())
            {
                sum.Add(doc); int freq = p.Freq; sum.Add(freq);
                if (terms.HasPositions) for (int i = 0; i < freq; i++) { sum.Add(p.NextPosition()); sum.Add(p.StartOffset); sum.Add(p.EndOffset); sum.Add(p.GetPayload()); }
            }
        }
    }

    private static void Postings(LeafReader r, FieldInfo f)
    {
        Terms terms = r.GetTerms(f.Name); if (terms == null) return;
        Sum sum = new(); All(terms, sum);
        Console.WriteLine($"  terms {terms.Count} {terms.SumTotalTermFreq} {terms.SumDocFreq} {terms.DocCount} {terms.Min.Utf8ToString()} {terms.Max.Utf8ToString()}: {sum}");
        Sum seeks = new(); TermsEnum t = terms.GetIterator(); Dice d = new(3); PostingsEnum? p = null;
        for (int i = 0; i < 300; i++)
        {
            TermsEnum.SeekStatus status = t.SeekCeil(new BytesRef(Dice.Word(d.Next(Vocabulary * 2))));
            seeks.Add(status == TermsEnum.SeekStatus.End ? 2 : status == TermsEnum.SeekStatus.Found ? 1 : 0);
            if (status == TermsEnum.SeekStatus.End) continue;
            seeks.Add(t.Term);
            p = t.GetPostings(p, PostingsEnum.Freqs);
            for (int doc = p.Advance(d.Next(r.MaxDoc)); doc != End; doc = doc + 40 < r.MaxDoc ? p.Advance(doc + 40) : End) { seeks.Add(doc); seeks.Add(p.Freq); }
        }

        Console.WriteLine("  seeks " + seeks);
        if (r.GetNormValues(f.Name) is { } norms) { Sum n = new(); Numbers(norms, n); Console.WriteLine("  norms " + n); }
    }

    private static void Numbers(NumericDocValues v, Sum sum) { for (int doc = v.NextDoc(); doc != End; doc = v.NextDoc()) { sum.Add(doc); sum.Add(v.LongValue); } }

    private static void DocValues(LeafReader r, FieldInfo f)
    {
        Sum sum = new();
        switch (f.DocValuesType)
        {
            case DocValuesType.None: return;
            case DocValuesType.Numeric: Numbers(r.GetNumericDocValues(f.Name), sum); break;
            case DocValuesType.Binary: { BinaryDocValues v = r.GetBinaryDocValues(f.Name); for (int doc = v.NextDoc(); doc != End; doc = v.NextDoc()) { sum.Add(doc); sum.Add(v.BinaryValue); } break; }
            case DocValuesType.Sorted: { SortedDocValues v = r.GetSortedDocValues(f.Name); for (int doc = v.NextDoc(); doc != End; doc = v.NextDoc()) { sum.Add(doc); sum.Add(v.OrdValue); } for (int i = 0; i < v.ValueCount; i++) sum.Add(v.LookupOrd(i)); break; }
            case DocValuesType.SortedNumeric: { SortedNumericDocValues v = r.GetSortedNumericDocValues(f.Name); for (int doc = v.NextDoc(); doc != End; doc = v.NextDoc()) { sum.Add(doc); for (int i = v.DocValueCount; i > 0; i--) sum.Add(v.NextValue()); } break; }
            case DocValuesType.SortedSet: { SortedSetDocValues v = r.GetSortedSetDocValues(f.Name); for (int doc = v.NextDoc(); doc != End; doc = v.NextDoc()) { sum.Add(doc); for (int i = v.DocValueCount; i > 0; i--) sum.Add(v.NextOrd()); } for (long i = 0; i < v.ValueCount; i++) sum.Add(v.LookupOrd(i)); break; }
        }

        Console.WriteLine("  doc values " + sum);
        if (r.GetDocValuesSkipper(f.Name) is not { } s) return;
        Sum skips = new(); skips.Add(s.MinValue); skips.Add(s.MaxValue); skips.Add(s.DocCount);
        for (s.Advance(0); s.GetMinDocID(0) != End; s.Advance(s.GetMaxDocID(0) + 1)) for (int l = 0; l < s.NumLevels; l++) { skips.Add(s.GetMinDocID(l)); skips.Add(s.GetMaxDocID(l)); skips.Add(s.GetMinValue(l)); skips.Add(s.GetMaxValue(l)); skips.Add(s.GetDocCount(l)); }
        Console.WriteLine("  skips " + skips);
    }

    private sealed class Visitor(Sum sum) : PointValues.IntersectVisitor
    {
        public override void Visit(int doc) => throw new InvalidOperationException();
        public override void Visit(int doc, byte[] value) { sum.Add(doc); sum.Add(value); }
        public override PointValues.Relation Compare(byte[] min, byte[] max) { sum.Add(min); sum.Add(max); return PointValues.Relation.CellCrossesQuery; }
    }

    private static void Points(LeafReader r, FieldInfo f)
    {
        if (r.GetPointValues(f.Name) is not { } v) return;
        Sum sum = new(); sum.Add(v.MinPackedValue); sum.Add(v.MaxPackedValue); v.Intersect(new Visitor(sum));
        Console.WriteLine($"  points {v.Count} {v.DocCount}: {sum}");
    }

    private static void Vectors(LeafReader r, FieldInfo f)
    {
        if (f.VectorDimension == 0) return;
        Sum sum = new();
        if (f.VectorEncoding == VectorEncoding.Byte)
        {
            ByteVectorValues v = r.GetByteVectorValues(f.Name); var it = v.GetIterator();
            for (int doc = it.NextDoc(); doc != End; doc = it.NextDoc()) { sum.Add(doc); sum.Add(v.GetVectorValue(it.Index)); }
        }
        else
        {
            FloatVectorValues v = r.GetFloatVectorValues(f.Name); var it = v.GetIterator();
            for (int doc = it.NextDoc(); doc != End; doc = it.NextDoc()) { sum.Add(doc); foreach (float x in v.GetVectorValue(it.Index)) sum.Add(BitConverter.SingleToInt32Bits(x)); }
        }

        Console.WriteLine("  vectors " + sum);
    }

    private static void Ask(DirectoryReader reader)
    {
        IndexSearcher s = new(reader) { QueryCache = null! };
        string a = Dice.Word(1), b = Dice.Word(4), c = Dice.Word(33), rare = Dice.Word(2000);
        Dice d = new(99); float[] near16 = d.Floats(16), near40 = d.Floats(40), near41 = d.Floats(41), near64 = d.Floats(64); byte[] nearBytes = d.Bytes(24);
        static Query Is(string field, string word) => new TermQuery(new Term(field, word));
        Query[] queries =
        [
            Is("text", a), Is("title", b), Is("text", rare),
            new BooleanQuery.Builder().Add(Is("text", a), Occur.Must).Add(Is("text", b), Occur.Must).Add(Is("title", c), Occur.Should).Build(),
            new BooleanQuery.Builder().Add(Is("text", a), Occur.Should).Add(Is("text", b), Occur.Should).Add(Is("body", c), Occur.Should).SetMinimumNumberShouldMatch(2).Build(),
            new BooleanQuery.Builder().Add(Is("text", a), Occur.Must).Add(Is("tag", Dice.Word(3)), Occur.MustNot).Add(IntPoint.NewRangeQuery("p-int", -200, 300), Occur.Filter).Build(),
            new PhraseQuery("text", a, b), new PhraseQuery(4, "text", a, b), new PhraseQuery("body", Dice.Word(2), Dice.Word(5)),
            new PrefixQuery(new Term("text", "da")), new WildcardQuery(new Term("text", "?b*")), new FuzzyQuery(new Term("text", Dice.Word(300)), 1), new RegexpQuery(new Term("text", "[a-c]+d.*")),
            new DisjunctionMaxQuery([Is("text", a), Is("title", a)], 0.1f), new BoostQuery(Is("text", c), 2.5f),
            new SynonymQuery.Builder("text").AddTerm(new Term("text", a)).AddTerm(new Term("text", c), 0.5f).Build(),
            new TermInSetQuery("tag", [new BytesRef(Dice.Word(1)), new BytesRef(Dice.Word(25)), new BytesRef(Dice.Word(99))]), new ConstantScoreQuery(Is("text", b)),
            LongPoint.NewRangeQuery("p-long", [long.MinValue / 2, 3], [long.MaxValue / 3, 20]), DoublePoint.NewRangeQuery("p-double", [10, 0, -5], [60, 1e5, 0]), FloatPoint.NewRangeQuery("p-float", 100f, 900f),
            NumericDocValuesField.NewSlowRangeQuery("n-skip", 100, 180), SortedNumericDocValuesField.NewSlowRangeQuery("nums", -100, 900), SortedSetDocValuesField.NewSlowRangeQuery("set", new BytesRef("b"), new BytesRef("d"), true, false),
            new FieldExistsQuery("n-sparse"), new FieldExistsQuery("text"), MatchAllDocsQuery.Instance,
            new KnnByteVectorQuery("v-byte", nearBytes, 20), new KnnByteVectorQuery("v-byte", nearBytes, 20, Is("text", a)), new KnnFloatVectorQuery("v-float", near16, 20),
            new KnnFloatVectorQuery("v-8", near40, 20), new KnnFloatVectorQuery("v-4", near41, 20), new KnnFloatVectorQuery("v-1", near64, 20),
        ];
        Sort[] sorts = [new(new SortField("n-gcd", SortFieldType.Long, true), SortField.FieldDoc), new(new SortField("o-few", SortFieldType.String), new SortField("n-all", SortFieldType.Long)), new(new SortedNumericSortField("nums", SortFieldType.Long), SortField.FieldScore, SortField.FieldDoc)];
        for (int i = 0; i < queries.Length; i++)
        {
            StringBuilder line = new($"query {i} {s.Count(queries[i])}:");
            foreach (ScoreDoc hit in s.Search(queries[i], 15).ScoreDocs) line.Append($" {hit.Doc}/{BitConverter.SingleToInt32Bits(hit.Score):x}");
            foreach (Sort sort in sorts) { line.Append(" |"); foreach (ScoreDoc hit in s.Search(queries[i], 8, sort).ScoreDocs) line.Append($" {hit.Doc}"); }
            Console.WriteLine(line);
        }

        Console.WriteLine(s.Explain(queries[3], s.Search(queries[3], 1).ScoreDocs[0].Doc).ToString().Trim());
    }

    public static void Analyze(string file)
    {
        using StandardAnalyzer analyzer = new(); Sum all = new();
        foreach (string line in File.ReadLines(file))
        {
            using TokenStream t = analyzer.GetTokenStream("f", new StringReader(line));
            var term = t.AddAttribute<ICharTermAttribute>(); var offset = t.AddAttribute<IOffsetAttribute>(); var gap = t.AddAttribute<IPositionIncrementAttribute>(); var type = t.AddAttribute<ITypeAttribute>();
            t.Reset();
            while (t.IncrementToken()) { all.Add(term.ToString()!); all.Add(offset.StartOffset); all.Add(offset.EndOffset); all.Add(gap.PositionIncrement); all.Add(type.Type); }
            t.End();
            all.Add(offset.EndOffset);
        }

        Console.WriteLine("tokens " + all);
    }

    private static void PrintFacet(string tag, FacetResult? result) =>
        Console.WriteLine(tag + " " + (result == null ? "null" : result.ToString()!.TrimEnd()));

    public static void ReadFacets(string path)
    {
        FacetsConfig config = Writing.FacetsConfig();
        using LDir indexDir = FSDirectory.Open(new DirectoryInfo(Path.Combine(path, "index")));
        using LDir taxoDir = FSDirectory.Open(new DirectoryInfo(Path.Combine(path, "taxo")));
        using (CheckIndex check = new(indexDir)) Console.WriteLine("clean-index " + Java(check.DoCheckIndex().Clean));
        using (CheckIndex check = new(taxoDir)) Console.WriteLine("clean-taxo " + Java(check.DoCheckIndex().Clean));
        using DirectoryReader reader = DirectoryReader.Open(indexDir);
        using DirectoryTaxonomyReader taxoReader = new(taxoDir);
        Console.WriteLine($"facets docs={reader.NumDocs} taxo={taxoReader.Size}");
        IndexSearcher searcher = new(reader) { QueryCache = null! };
        Query q = new TermQuery(new Term("text", Dice.Word(1)));

        FacetsCollector fcAll = searcher.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());
        Facets taxoAll = new FastTaxonomyFacetCounts(taxoReader, config, fcAll);
        PrintFacet("taxo-all-brand", taxoAll.GetTopChildren(10, "brand"));
        PrintFacet("taxo-all-cat", taxoAll.GetTopChildren(10, "cat"));
        PrintFacet("taxo-all-cat-c0", taxoAll.GetTopChildren(10, "cat", "c0"));
        Console.WriteLine("taxo-all-specific " + taxoAll.GetSpecificValue("cat", "c0"));

        FacetsCollector fcQ = searcher.Search(q, new FacetsCollectorManager());
        Facets taxoQ = new FastTaxonomyFacetCounts(taxoReader, config, fcQ);
        PrintFacet("taxo-q-brand", taxoQ.GetTopChildren(10, "brand"));
        PrintFacet("taxo-q-cat", taxoQ.GetTopChildren(10, "cat"));
        foreach (FacetResult dim in taxoQ.GetAllDims(10)) PrintFacet("taxo-q-dim", dim);

        SortedSetDocValuesReaderState ssdvState = new DefaultSortedSetDocValuesReaderState(reader, "$facets.ssdv", config);
        Facets ssdvAll = new SortedSetDocValuesFacetCounts(ssdvState);
        PrintFacet("ssdv-all-brand", ssdvAll.GetTopChildren(10, "ssdv_brand"));
        PrintFacet("ssdv-all-cat", ssdvAll.GetTopChildren(10, "ssdv_cat"));
        PrintFacet("ssdv-all-cat-c0", ssdvAll.GetTopChildren(10, "ssdv_cat", "c0"));

        Facets ssdvQ = new SortedSetDocValuesFacetCounts(ssdvState, fcQ);
        PrintFacet("ssdv-q-brand", ssdvQ.GetTopChildren(10, "ssdv_brand"));
        PrintFacet("ssdv-q-cat", ssdvQ.GetTopChildren(10, "ssdv_cat"));
        foreach (FacetResult dim in ssdvQ.GetAllDims(10)) PrintFacet("ssdv-q-dim", dim);

        Facets longRanges = new LongRangeFacetCounts("price", fcQ,
            new Lucene.Facet.Ranges.LongRange("<1000", 0, true, 1000, false),
            new Lucene.Facet.Ranges.LongRange("1000-5000", 1000, true, 5000, true),
            new Lucene.Facet.Ranges.LongRange("3000-8000", 3000, true, 8000, false),
            new Lucene.Facet.Ranges.LongRange(">=5000", 5000, true, 10000, true));
        PrintFacet("range-long", longRanges.GetTopChildren(10, "price"));

        Facets doubleRanges = new DoubleRangeFacetCounts("rating", fcQ,
            new Lucene.Facet.Ranges.DoubleRange("<5", 0.0, true, 5.0, false),
            new Lucene.Facet.Ranges.DoubleRange("5-15", 5.0, true, 15.0, true),
            new Lucene.Facet.Ranges.DoubleRange(">15", 15.0, false, 25.0, true));
        PrintFacet("range-double", doubleRanges.GetTopChildren(10, "rating"));

        DrillDownQuery dsTaxoQuery = new(config, q);
        dsTaxoQuery.Add("brand", "b0");
        dsTaxoQuery.Add("cat", "c0");
        DrillSideways.DrillSidewaysResult dsTaxo = new DrillSideways(searcher, config, taxoReader).Search(dsTaxoQuery, 10);
        Console.WriteLine("ds-taxo-hits=" + dsTaxo.Hits.TotalHits.Value);
        PrintFacet("ds-taxo-brand", dsTaxo.Facets.GetTopChildren(10, "brand"));
        PrintFacet("ds-taxo-cat", dsTaxo.Facets.GetTopChildren(10, "cat"));

        DrillDownQuery dsSsdvQuery = new(config, q);
        dsSsdvQuery.Add("ssdv_brand", "b0");
        dsSsdvQuery.Add("ssdv_cat", "c0");
        DrillSideways.DrillSidewaysResult dsSsdv = new DrillSideways(searcher, config, ssdvState).Search(dsSsdvQuery, 10);
        Console.WriteLine("ds-ssdv-hits=" + dsSsdv.Hits.TotalHits.Value);
        PrintFacet("ds-ssdv-brand", dsSsdv.Facets.GetTopChildren(10, "ssdv_brand"));
        PrintFacet("ds-ssdv-cat", dsSsdv.Facets.GetTopChildren(10, "ssdv_cat"));

        PrintFacet("assoc-int-sum", new TaxonomyFacetIntAssociations("$facets.int", taxoReader, config, fcQ, AssociationAggregationFunction.Sum).GetTopChildren(10, "int_assoc"));
        PrintFacet("assoc-int-max", new TaxonomyFacetIntAssociations("$facets.int", taxoReader, config, fcQ, AssociationAggregationFunction.Max).GetTopChildren(10, "int_assoc"));
        PrintFacet("assoc-float-sum", new TaxonomyFacetFloatAssociations("$facets.float", taxoReader, config, fcQ, AssociationAggregationFunction.Sum).GetTopChildren(10, "float_assoc"));
        PrintFacet("assoc-float-max", new TaxonomyFacetFloatAssociations("$facets.float", taxoReader, config, fcQ, AssociationAggregationFunction.Max).GetTopChildren(10, "float_assoc"));
    }

    public static void ReadHighlight(string path)
    {
        string[] fixedTexts =
        [
            "Dr. Smith tested Apache Lucene at 3.14 p.m. today. Fast search engines highlight each matching passage accurately, e.g. with UnifiedHighlighter!",
            "In der gro\u00dfen Stra\u00dfe pr\u00fcft man das Caf\u00e9 und die Suche. Eine schnelle Suchmaschine liefert gute Ergebnisse mit pr\u00e4zisen Treffern.",
            "L'algorithme de recherche rapide trouve chaque document au caf\u00e9. Lucene propose un surligneur performant pour les requ\u00eates complexes.",
            "\u65e5\u672c\u8a9e\u306e\u691c\u7d22\u30a8\u30f3\u30b8\u30f3\u3002\u9ad8\u901f\u306a\u30cf\u30a4\u30e9\u30a4\u30c8\u3002",
        ];
        Analyzer analyzer = new StandardAnalyzer();
        using LDir dir = FSDirectory.Open(new DirectoryInfo(path));
        using (CheckIndex check = new(dir)) Console.WriteLine("clean-highlight " + (check.DoCheckIndex().Clean ? "true" : "false"));
        using DirectoryReader reader = DirectoryReader.Open(dir);
        Console.WriteLine("highlight docs=" + reader.NumDocs);
        IndexSearcher searcher = new(reader) { QueryCache = null! };
        StoredFields stored = reader.GetStoredFields();

        (string Name, Query Query)[] QueriesFor(string field) =>
        [
            ("term", new TermQuery(new Term(field, "search"))),
            ("bool", new BooleanQuery.Builder().Add(new TermQuery(new Term(field, "search")), Occur.Should).Add(new TermQuery(new Term(field, "engine")), Occur.Should).Build()),
            ("phrase", new PhraseQuery(field, "fast", "search")),
            ("prefix", new PrefixQuery(new Term(field, "high"))),
            ("multi", new BooleanQuery.Builder().Add(new TermQuery(new Term(field, "lucene")), Occur.Must).Add(new TermQuery(new Term(field, "document")), Occur.Should).Add(new PhraseQuery(field, "fast", "search"), Occur.Should).Build()),
        ];

        UnifiedHighlighter uhSentence = UnifiedHighlighter.GetBuilder(searcher, analyzer).Build();
        foreach (string field in new[] { "body", "body_offsets", "body_tv" })
        {
            foreach ((string qname, Query q) in QueriesFor(field))
            {
                TopDocs top = searcher.Search(q, 50, Sort.Indexorder);
                string[] snippets = uhSentence.Highlight(field, q, top, 2);
                for (int k = 0; k < snippets.Length; k++) Console.WriteLine($"uh-{field}-{qname}-{k} {snippets[k] ?? "<null>"}");
            }
        }

        // the terms of a passage told apart, where the text is analyzed again
        UnifiedHighlighter uhBest = UnifiedHighlighter.GetBuilder(searcher, analyzer).WithPassageRelevancyOverSpeed(false).WithWeightMatches(false).Build();
        foreach ((string qname, Query q) in QueriesFor("body"))
        {
            TopDocs top = searcher.Search(q, 50, Sort.Indexorder);
            string[] snippets = uhBest.Highlight("body", q, top, 1);
            for (int k = 0; k < snippets.Length; k++) Console.WriteLine($"uh-body-best-{qname}-{k} {snippets[k] ?? "<null>"}");
        }

        UnifiedHighlighter uhWord = UnifiedHighlighter.GetBuilder(searcher, analyzer).WithBreakIterator(() => BreakIterator.GetWordInstance(Locale.Root)).Build();
        {
            Query qBoolOffsets = QueriesFor("body_offsets")[1].Query;
            TopDocs top = searcher.Search(qBoolOffsets, 50, Sort.Indexorder);
            string[] snippets = uhWord.Highlight("body_offsets", qBoolOffsets, top, 2);
            for (int k = 0; k < snippets.Length; k++) Console.WriteLine($"uh-body_offsets-word-bool-{k} {snippets[k] ?? "<null>"}");
        }

        FastVectorHighlighter fvh = new(true, true, new SimpleFragListBuilder(), new SimpleFragmentsBuilder(new BreakIteratorBoundaryScanner(BreakIterator.GetWordInstance(Locale.Root))));
        foreach ((string qname, Query q) in QueriesFor("body_tv"))
        {
            TopDocs top = searcher.Search(q, 50, Sort.Indexorder);
            FieldQuery fq = fvh.GetFieldQuery(q, reader);
            foreach (ScoreDoc hit in top.ScoreDocs)
            {
                string[] frags = fvh.GetBestFragments(fq, reader, hit.Doc, "body_tv", 80, 2);
                Console.WriteLine($"fvh-{qname}-{hit.Doc} {(frags == null ? "<null>" : string.Join(" | ", frags))}");
            }
        }

        foreach ((string qname, Query q) in QueriesFor("body"))
        {
            TopDocs top = searcher.Search(q, 50, Sort.Indexorder);
            Highlighter hl = new(new SimpleHTMLFormatter("<b>", "</b>"), new QueryScorer(q, reader, "body")) { TextFragmenter = new SimpleFragmenter(80) };
            foreach (ScoreDoc hit in top.ScoreDocs)
            {
                string text = stored.GetDocument(hit.Doc).Get("body");
                string[] frags = hl.GetBestFragments(analyzer, "body", text, 2);
                Console.WriteLine($"orig-{qname}-{hit.Doc} {(frags == null ? "<null>" : string.Join(" | ", frags))}");
            }
        }

        MatchHighlighter mh = new MatchHighlighter(searcher, analyzer)
            .AppendFieldHighlighter(FieldValueHighlighters.Highlighted(80, 2, new Lucene.Search.MatchHighlight.PassageFormatter("...", "<b>", "</b>"), _ => true))
            .AppendFieldHighlighter(FieldValueHighlighters.SkipRemaining());
        foreach (string field in new[] { "body", "body_offsets" })
        {
            foreach ((string qname, Query q) in QueriesFor(field))
            {
                TopDocs top = searcher.Search(q, 50, Sort.Indexorder);
                foreach (MatchHighlighter.DocHighlights dh in mh.Highlight(top, q))
                {
                    foreach (KeyValuePair<string, IList<string>> entry in dh.Fields.OrderBy(e => e.Key, StringComparer.Ordinal))
                        Console.WriteLine($"match-{field}-{qname}-{dh.DocId} {entry.Key}:{string.Join(" | ", entry.Value)}");
                }
            }
        }

        for (int idx = 0; idx < 3; idx++)
        {
            MemoryIndex mi = new(true, true);
            mi.AddField("body", fixedTexts[idx], analyzer);
            mi.Freeze();
            foreach ((string qname, Query q) in QueriesFor("body"))
            {
                float score = mi.Search(q);
                Console.WriteLine($"memory-{idx}-{qname} {BitConverter.SingleToInt32Bits(score):x8}");
            }
        }
    }

    private static void PrintHits(string tag, IndexSearcher s, Query q, int n, Sort? sort = null)
    {
        TopDocs top = sort == null ? s.Search(q, n) : s.Search(q, n, sort);
        StringBuilder line = new($"{tag} {s.Count(q)}:");
        foreach (ScoreDoc hit in top.ScoreDocs)
            line.Append($" {hit.Doc}/{(sort == null ? BitConverter.SingleToInt32Bits(hit.Score).ToString("x8") : "s")}");
        Console.WriteLine(line);
    }

    private static void PrintGroups(string tag, TopGroups<BytesRef> groups, ICollection<BytesRef>? allGroups = null, IBits? heads = null)
    {
        Console.WriteLine($"{tag} hits={groups.TotalHitCount} grouped={groups.TotalGroupedHitCount} groups={groups.Groups.Length} totalGroups={groups.TotalGroupCount?.ToString() ?? "null"}");
        foreach (GroupDocs<BytesRef> g in groups.Groups)
        {
            StringBuilder line = new($"  {(g.GroupValue == null ? "<null>" : g.GroupValue.Utf8ToString())} total={g.TotalHits.Value} max={(float.IsNaN(g.MaxScore) ? "NaN" : BitConverter.SingleToInt32Bits(g.MaxScore).ToString("x8"))}:");
            foreach (ScoreDoc sd in g.ScoreDocs) line.Append($" {sd.Doc}");
            Console.WriteLine(line);
        }

        if (allGroups != null) Console.WriteLine($"{tag}-all-groups {allGroups.Count}");
        if (heads != null)
        {
            int count = 0;
            for (int i = 0; i < heads.Length; i++) if (heads.Get(i)) count++;
            Console.WriteLine($"{tag}-heads {count}");
        }
    }

    public static void ReadJoin(string path)
    {
        using LDir dir = FSDirectory.Open(new DirectoryInfo(path));
        using (CheckIndex check = new(dir)) Console.WriteLine("clean-join " + Java(check.DoCheckIndex().Clean));
        using DirectoryReader reader = DirectoryReader.Open(dir);
        IBitSetProducer parentsFilter = new QueryBitSetProducer(new TermQuery(new Term("type", "parent")));
        IBitSetProducer childrenFilter = new QueryBitSetProducer(new TermQuery(new Term("type", "child")));
        CheckJoinIndex.Check(reader, parentsFilter);
        Console.WriteLine($"join docs={reader.NumDocs} maxDoc={reader.MaxDoc}");

        IndexSearcher s = new(reader) { QueryCache = null! };
        Query childQuery = new BooleanQuery.Builder()
            .Add(new TermQuery(new Term("type", "child")), Occur.Filter)
            .Add(new BooleanQuery.Builder()
                .Add(new TermQuery(new Term("text", "alpha")), Occur.Should)
                .Add(new TermQuery(new Term("color", "red")), Occur.Should)
                .Build(), Occur.Must)
            .Build();
        Query parentTypeQuery = new TermQuery(new Term("type", "parent"));

        foreach (JoinScoreMode mode in new[] { JoinScoreMode.None, JoinScoreMode.Avg, JoinScoreMode.Max, JoinScoreMode.Total, JoinScoreMode.Min })
            PrintHits($"parent-{mode}", s, new ToParentBlockJoinQuery(childQuery, parentsFilter, mode), 10);

        Query parentMax = new ToParentBlockJoinQuery(childQuery, parentsFilter, JoinScoreMode.Max);
        PrintHits("parent-sort-size-min", s, parentMax, 10, new Sort(new ToParentBlockJoinSortField("size", SortFieldType.Int, false, false, parentsFilter, childrenFilter), SortField.FieldDoc));
        PrintHits("parent-sort-size-max", s, parentMax, 10, new Sort(new ToParentBlockJoinSortField("size", SortFieldType.Int, true, true, parentsFilter, childrenFilter), SortField.FieldDoc));
        PrintHits("parent-sort-color-min", s, parentMax, 10, new Sort(new ToParentBlockJoinSortField("color", SortFieldType.String, false, false, parentsFilter, childrenFilter), SortField.FieldDoc));
        PrintHits("parent-sort-color-max", s, parentMax, 10, new Sort(new ToParentBlockJoinSortField("color", SortFieldType.String, true, true, parentsFilter, childrenFilter), SortField.FieldDoc));

        Query parentBrand = new BooleanQuery.Builder()
            .Add(parentTypeQuery, Occur.Must)
            .Add(new TermQuery(new Term("brand", "brand1")), Occur.Must)
            .Build();
        PrintHits("to-child", s, new ToChildBlockJoinQuery(parentBrand, parentsFilter), 15);

        TopDocs oneParent = s.Search(new TermQuery(new Term("id", "20")), 1);
        int parentDocId = oneParent.ScoreDocs[0].Doc;
        PrintHits("parent-children", s, new ParentChildrenBlockJoinQuery(parentsFilter, childQuery, parentDocId), 10);

        Query fromQuery = new TermQuery(new Term("color", "blue"));
        PrintHits("join-terms-none", s, JoinUtil.CreateJoinQuery("join_key", false, "join_key", fromQuery, s, JoinScoreMode.None), 10);
        PrintHits("join-terms-avg", s, JoinUtil.CreateJoinQuery("join_key", false, "join_key", fromQuery, s, JoinScoreMode.Avg), 10);

        SortedDocValues[] leafDvs = [.. reader.Leaves.Select(l => Lucene.Index.DocValues.GetSorted(l.Reader, "join_key"))];
        OrdinalMap ordinalMap = OrdinalMap.Build(null, leafDvs, PackedInts.Default);
        PrintHits("join-ord-none", s, JoinUtil.CreateJoinQuery("join_key", fromQuery, parentTypeQuery, s, JoinScoreMode.None, ordinalMap), 10);
        PrintHits("join-ord-max", s, JoinUtil.CreateJoinQuery("join_key", fromQuery, parentTypeQuery, s, JoinScoreMode.Max, ordinalMap), 10);

        GroupingSearch gsRel = new GroupingSearch("brand").SetGroupDocsLimit(3).SetAllGroups(true).SetAllGroupHeads(true);
        PrintGroups("group-rel", gsRel.Search<BytesRef>(s, parentTypeQuery, 0, 12), gsRel.GetAllMatchingGroups<BytesRef>(), gsRel.AllGroupHeads);

        GroupingSearch gsPrice = new GroupingSearch("brand").SetGroupSort(new Sort(new SortField("price", SortFieldType.Int), SortField.FieldDoc)).SetSortWithinGroup(new Sort(new SortField("price", SortFieldType.Int, true), SortField.FieldDoc)).SetGroupDocsLimit(3).SetAllGroups(true).SetAllGroupHeads(true);
        PrintGroups("group-price", gsPrice.Search<BytesRef>(s, parentTypeQuery, 0, 12), gsPrice.GetAllMatchingGroups<BytesRef>(), gsPrice.AllGroupHeads);

        Weight endDocsWeight = s.CreateWeight(s.Rewrite(parentTypeQuery), Lucene.Search.ScoreMode.CompleteNoScores, 1);
        BlockGroupingCollectorManager<BytesRef> blockMgr = new(new Sort(new SortField("price", SortFieldType.Int), SortField.FieldDoc), 0, 10, false, endDocsWeight, Sort.Indexorder, 0, 3);
        PrintGroups("group-block", s.Search(childQuery, blockMgr));

        foreach (bool byCount in new[] { true, false })
        {
            GroupedFacetResult gfr = s.Search(parentTypeQuery, new TermGroupFacetCollectorManager("brand", "category", false, null, 20, 0, byCount));
            StringBuilder line = new($"group-facet-{Java(byCount)} total={gfr.TotalCount} missing={gfr.TotalMissingCount}:");
            foreach (GroupedFacetResult.FacetEntry entry in gfr.GetFacetEntries(0, 20))
                line.Append($" {entry.Value.Utf8ToString()}={entry.Count}");
            Console.WriteLine(line);
        }
    }

    private sealed class CategoryBitsProducer(string field, string value) : BitsProducer
    {
        public override IBits GetBits(LeafReaderContext context)
        {
            FixedBitSet bits = new(context.Reader.MaxDoc);
            Terms? terms = context.Reader.GetTerms(field);
            if (terms != null)
            {
                TermsEnum te = terms.GetIterator();
                if (te.SeekExact(new BytesRef(value)))
                {
                    PostingsEnum pe = te.GetPostings(null!, PostingsEnum.None);
                    int doc;
                    while ((doc = pe.NextDoc()) != DocIdSetIterator.NoMoreDocs) bits.Set(doc);
                }
            }

            return bits;
        }
    }

    private static void PrintSuggest(string tag, SuggestIndexSearcher s, CompletionQuery q, int n, bool skipDuplicates)
    {
        TopSuggestDocs top = s.Suggest(q, n, skipDuplicates);
        StringBuilder line = new($"{tag} {top.TotalHits.Value}:");
        foreach (TopSuggestDocs.SuggestScoreDoc sd in top.ScoreLookupDocs())
            line.Append($" {sd.Key.Replace(' ', '_')}/{sd.Doc}/{BitConverter.SingleToInt32Bits(sd.Score):x8}/{sd.Context ?? "<null>"}");
        Console.WriteLine(line);
    }

    private static void PrintLookup(string tag, IList<Lookup.LookupResult> results)
    {
        StringBuilder line = new($"{tag} {results.Count}:");
        foreach (Lookup.LookupResult r in results)
            line.Append($" {r.Key.Replace(' ', '_')}/{(r.HighlightKey == null ? "<null>" : r.HighlightKey.ToString()!.Replace(' ', '_'))}/{r.Value}/{(r.Payload == null ? "<null>" : r.Payload.Utf8ToString())}");
        Console.WriteLine(line);
    }

    public static void ReadSuggest(string path)
    {
        Analyzer analyzer = new CompletionAnalyzer(new StandardAnalyzer());
        string indexPath = Path.Combine(path, "index");
        using (LDir dir = FSDirectory.Open(new DirectoryInfo(indexPath)))
        {
            using (CheckIndex check = new(dir)) Console.WriteLine("clean-suggest " + Java(check.DoCheckIndex().Clean));
            using DirectoryReader reader = DirectoryReader.Open(dir);
            Console.WriteLine($"suggest docs={reader.NumDocs} maxDoc={reader.MaxDoc}");
            for (int li = 0; li < reader.Leaves.Count; li++)
            {
                LeafReader leaf = reader.Leaves[li].Reader;
                foreach (string field in new[] { "suggest", "ctx_suggest" })
                {
                    if (leaf.GetTerms(field) is CompletionTerms ct)
                        Console.WriteLine($"completion-terms leaf={li} field={field} type={ct.GetSuggestType()} min={ct.MinWeight} max={ct.MaxWeight}");
                }
            }

            SuggestIndexSearcher s = new(reader) { QueryCache = null! };
            foreach (string prefix in new[] { "a", "al", "ap" })
            {
                foreach (bool skipDup in new[] { false, true })
                    PrintSuggest($"prefix-{prefix}-{Java(skipDup)}", s, new PrefixCompletionQuery(analyzer, new Term("suggest", prefix)), 10, skipDup);
            }

            foreach (bool skipDup in new[] { false, true })
                PrintSuggest($"fuzzy-aple-{Java(skipDup)}", s, new FuzzyCompletionQuery(analyzer, new Term("suggest", "aple")), 10, skipDup);

            PrintSuggest("regex-a[lp]", s, new RegexCompletionQuery(new Term("suggest", "a[lp]")), 10, false);

            ContextQuery ctxSingle = new(new PrefixCompletionQuery(analyzer, new Term("ctx_suggest", "a")));
            ctxSingle.AddContext("books");
            PrintSuggest("ctx-single", s, ctxSingle, 10, false);

            ContextQuery ctxBoost = new(new PrefixCompletionQuery(analyzer, new Term("ctx_suggest", "a")));
            ctxBoost.AddContext("books", 2.0f);
            ctxBoost.AddContext("music", 1.5f);
            PrintSuggest("ctx-boost", s, ctxBoost, 10, false);

            ContextQuery ctxNonExact = new(new PrefixCompletionQuery(analyzer, new Term("ctx_suggest", "a")));
            ctxNonExact.AddContext("b", 1.0f, false);
            PrintSuggest("ctx-nonexact", s, ctxNonExact, 10, false);

            ContextQuery ctxMandatory = new(new PrefixCompletionQuery(analyzer, new Term("ctx_suggest", "a")));
            ctxMandatory.AddContext("books", 2.0f, true);
            ctxMandatory.AddContext("games", 1.0f, false);
            PrintSuggest("ctx-multi", s, ctxMandatory, 10, false);

            BitsProducer cat1 = new CategoryBitsProducer("category", "cat1");
            PrintSuggest("prefix-filtered", s, new PrefixCompletionQuery(analyzer, new Term("suggest", "a"), cat1), 10, false);
        }

        string tempPath = Path.Combine(path, "tmp");
        using (LDir tmp = FSDirectory.Open(new DirectoryInfo(tempPath)))
        {
            AnalyzingSuggester analyzing = new(tmp, "an", new StandardAnalyzer());
            using (FileStream fs = File.OpenRead(Path.Combine(path, "analyzing.bin"))) analyzing.Load(fs);
            Console.WriteLine($"analyzing-count {analyzing.Count}");
            foreach (string prefix in new[] { "a", "al", "b" })
                PrintLookup($"analyzing-{prefix}", analyzing.DoLookup(prefix, false, 10));
        }

        IODir.Delete(tempPath, true);

        string infixPath = Path.Combine(path, "infix");
        using (AnalyzingInfixSuggester infix = new(FSDirectory.Open(new DirectoryInfo(infixPath)), new StandardAnalyzer(), new StandardAnalyzer(), 3, true))
        {
            Console.WriteLine($"infix-count {infix.Count}");
            foreach (string prefix in new[] { "a", "al", "ap" })
                PrintLookup($"infix-{prefix}", infix.DoLookup(prefix, 10, true, true));
            PrintLookup("infix-ctx", infix.DoLookup("a", new HashSet<BytesRef> { new("books"), new("music") }, 10, true, true));
        }
    }
}

// ---- both languages in turn

static class Both
{
    // the ids of segments are random numbers, unless a test gives them a seed: with the same one the files can be the same, to the byte
    private const string Seed = "1234abcd";

    private static string[] Run(string program, params string[] arguments)
    {
        ProcessStartInfo start = new(program, arguments) { RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, Environment = { ["tests.seed"] = Seed } };
        using Process process = Process.Start(start)!;
        Task<string> errors = process.StandardError.ReadToEndAsync(); string output = process.StandardOutput.ReadToEnd(); process.WaitForExit();
        if (process.ExitCode != 0) throw new InvalidOperationException($"{Path.GetFileName(program)} {string.Join(' ', arguments)} ended with {process.ExitCode}: {errors.Result}");
        return output.TrimEnd().Split('\n').Select(line => line.TrimEnd('\r')).ToArray();
    }

    /// <summary>Java's core without Gradle: it needs no other library.</summary>
    private static void Compile(string jdk, string lucene, string classes)
    {
        string core = Path.Combine(lucene, "lucene", "core", "src"), facet = Path.Combine(lucene, "lucene", "facet", "src"),
            queries = Path.Combine(lucene, "lucene", "queries", "src"), memory = Path.Combine(lucene, "lucene", "memory", "src"),
            highlighter = Path.Combine(lucene, "lucene", "highlighter", "src"), join = Path.Combine(lucene, "lucene", "join", "src"),
            grouping = Path.Combine(lucene, "lucene", "grouping", "src"), analysis = Path.Combine(lucene, "lucene", "analysis", "common", "src"),
            suggest = Path.Combine(lucene, "lucene", "suggest", "src"), parsers = Path.Combine(lucene, "lucene", "queryparser", "src"), list = classes + ".txt";
        File.WriteAllLines(list, new[] { Path.Combine(core, "java"), Path.Combine(core, "java25"), Path.Combine(facet, "java"), Path.Combine(queries, "java"), Path.Combine(memory, "java"), Path.Combine(highlighter, "java"), Path.Combine(join, "java"), Path.Combine(grouping, "java"), Path.Combine(analysis, "java"), Path.Combine(suggest, "java"), Path.Combine(parsers, "java") }
            .SelectMany(dir => IODir.GetFiles(dir, "*.java", SearchOption.AllDirectories))
            .Where(file => !file.Contains(Path.Combine("queryparser", "xml"))) // needs the sandbox
            .Where(file => Path.GetFileName(file) is not ("module-info.java" or "package-info.java")).Select(file => '"' + file.Replace('\\', '/') + '"'));
        Run(Path.Combine(jdk, "bin", "javac"), "-nowarn", "-proc:none", "--add-modules", "jdk.incubator.vector,jdk.management,java.logging", "-encoding", "UTF-8", "-d", classes, "@" + list);
        foreach (string resRoot in new[] { Path.Combine(core, "resources"), Path.Combine(analysis, "resources"), Path.Combine(suggest, "resources"), Path.Combine(parsers, "resources") })
        {
            foreach (string file in IODir.GetFiles(resRoot, "*", SearchOption.AllDirectories))
            {
                string rel = Path.GetRelativePath(resRoot, file);
                string to = Path.Combine(classes, rel);
                IODir.CreateDirectory(Path.GetDirectoryName(to)!);
                if (rel.Replace('\\', '/').StartsWith("META-INF/services/", StringComparison.Ordinal) && File.Exists(to))
                    File.AppendAllText(to, "\n" + File.ReadAllText(file));
                else
                    File.Copy(file, to, true);
            }
        }
    }

    public static int Compare(string jdk, string lucene, string folder, [CallerFilePath] string self = "")
    {
        string classes = Path.Combine(folder, "classes"), check = Path.Combine(folder, "check"), byJava = Path.Combine(folder, "java"), byUs = Path.Combine(folder, "dotnet");
        foreach (string old in new[] { check, byJava, byUs }) if (IODir.Exists(old)) IODir.Delete(old, true);
        IODir.CreateDirectory(check);
        if (!IODir.Exists(classes)) Compile(jdk, lucene, classes);
        string sources = Path.Combine(Path.GetDirectoryName(self)!, "index-check"), java = Path.Combine(jdk, "bin", "java");
        Run(Path.Combine(jdk, "bin", "javac"), ["-nowarn", "-encoding", "UTF-8", "-cp", classes, "-d", check, .. IODir.GetFiles(sources, "*.java")]);
        string[] Java(params string[] a) => Run(java, ["-Dtests.seed=" + Seed, "--add-modules", "jdk.incubator.vector", "--enable-native-access=ALL-UNNAMED", "-cp", classes + Path.PathSeparator + check, "IndexCheck", .. a]);
        string program = Environment.ProcessPath!; bool byDotnet = Path.GetFileNameWithoutExtension(program) == "dotnet"; // or by a starter of its own
        string[] Ours(params string[] a) => Run(program, byDotnet ? [typeof(Both).Assembly.Location, .. a] : a);
        Java("write", byJava); Ours("write", byUs);

        int different = 0;
        void Same(string what, string[] left, string[] right, bool exactly)
        {
            List<string> lines = [.. Enumerable.Range(0, Math.Max(left.Length, right.Length)).Select(i => (Line: i + 1, Left: left.ElementAtOrDefault(i) ?? "", Right: right.ElementAtOrDefault(i) ?? ""))
                .Where(l => l.Left != l.Right && (exactly || !Near(l.Left, l.Right))).Select(l => $"  line {l.Line}\n    {l.Left}\n    {l.Right}")];
            Console.WriteLine($"{(lines.Count == 0 ? $"same, {left.Length} lines" : $"{lines.Count} of {left.Length} lines differ")}: {what}"); different += lines.Count;
            foreach (string line in lines.Take(6)) Console.WriteLine(line[..Math.Min(line.Length, 600)]);
        }

        string[] javaByJava = Java("read", byJava), oursByOurs = Ours("read", byUs);
        Same("Java's index, read by Java and by us", javaByJava, Ours("read", byJava), true);
        Same("our index, read by Java and by us", Java("read", byUs), oursByOurs, true);
        Same("Java's index and ours, each read by its own", javaByJava, oursByOurs, false);
        Same("random texts, taken apart by Java's query parsers and by ours", Java("parse"), Ours("parse"), true);
        string texts = Path.Combine(folder, "texts"); Ours("texts", texts);
        Same("random texts, analyzed by all of Java's analyzers, tokenizers and filters and by ours", Java("tokens", texts), Ours("tokens", texts), true);
        foreach (string kind in new[] { "plain", "sorted" }) Files(kind, Path.Combine(byJava, kind), Path.Combine(byUs, kind));
        Files("facets/index", Path.Combine(byJava, "facets", "index"), Path.Combine(byUs, "facets", "index"));
        Files("facets/taxo", Path.Combine(byJava, "facets", "taxo"), Path.Combine(byUs, "facets", "taxo"));
        Files("highlight", Path.Combine(byJava, "highlight"), Path.Combine(byUs, "highlight"));
        Files("join", Path.Combine(byJava, "join"), Path.Combine(byUs, "join"));
        Files("suggest/index", Path.Combine(byJava, "suggest", "index"), Path.Combine(byUs, "suggest", "index"));
        Console.WriteLine(different == 0 ? "ALL THE SAME" : $"{different} lines differ");
        return different == 0 ? 0 : 1;
    }

    /// <summary>The same hits, with scores that differ in the last digits: how quantized vectors end up when their centre was added up in another order.</summary>
    private static bool Near(string left, string right)
    {
        string[] l = left.Split(' '), r = right.Split(' ');
        return left.StartsWith("query ") && l.Length == r.Length && l.Zip(r).All(pair => pair.First == pair.Second
            || pair.First.Split('/') is [var hit, var score] && pair.Second.Split('/') is [var other, var theirs] && hit == other && Math.Abs(Score(score) / Score(theirs) - 1) < 1e-5);
        static float Score(string bits) => BitConverter.Int32BitsToSingle(Convert.ToInt32(bits, 16));
    }

    private static void Files(string kind, string java, string ours)
    {
        List<string> same = [], order = [], other = [];
        foreach (string name in IODir.GetFiles(java).Concat(IODir.GetFiles(ours)).Select(f => Path.GetFileName(f)!).Distinct().Order(StringComparer.Ordinal))
        {
            byte[] l = File.Exists(Path.Combine(java, name)) ? File.ReadAllBytes(Path.Combine(java, name)) : [], r = File.Exists(Path.Combine(ours, name)) ? File.ReadAllBytes(Path.Combine(ours, name)) : [];
            (l.AsSpan().SequenceEqual(r) ? same : l.Length > 8 && r.Length > 8 && l[..^8].Order().SequenceEqual(r[..^8].Order()) ? order : other).Add(name);
        }

        Console.WriteLine($"files of the {kind} index: {same.Count} the same to the byte; {order.Count} where a map is written in another order: {string.Join(' ', order)}; others: {string.Join(' ', other)}");
    }
}
