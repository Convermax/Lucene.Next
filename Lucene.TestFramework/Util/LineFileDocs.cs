using Lucene.Document;
using Lucene.Index;
using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Tests.Util;
public class LineFileDocs : IDisposable
{
    /// <summary>
    /// Converts date formats for europarl ("2023-02-23") and enwiki ("12-JAN-2010 12:32:45.000") into
    /// {@link LocalDateTime}.
    /// </summary>
    public static readonly Func<string, LocalDateTime> DATE_FIELD_VALUE_TO_LOCALDATETIME = new AnonymousFunc().Apply;
    private sealed class AnonymousFunc/* : Func*/
    {
        internal readonly DateTimeFormatter euroParl = new DateTimeFormatterBuilder().ParseStrict().ParseCaseInsensitive().AppendPattern("uuuu-MM-dd").ToFormatter(Locale.ROOT);
        internal readonly DateTimeFormatter enwiki = new DateTimeFormatterBuilder().ParseStrict().ParseCaseInsensitive().AppendPattern("dd-MMM-uuuu HH:mm:ss['.'SSS]").ToFormatter(Locale.ROOT);
        public LocalDateTime Apply(string s)
        {
            if (s.Matches("^[0-9]{4}-[0-9]{2}-[0-9]{2}$"))
            {
                return euroParl.Parse(s, LocalDate.From).AtStartOfDay();
            }
            else
            {
                return enwiki.Parse(s, LocalDateTime.From);
            }
        }
    }

    private System.IO.StreamReader reader;
    // 64K
    private static readonly int BUFFER_SIZE = 1 << 16;
    private readonly AtomicInt32 id = new AtomicInt32();
    private readonly string path;
    private readonly Random random;
    /// <summary>
    /// If forever is true, we rewind the file at EOF (repeat the docs over and over)
    /// </summary>
    public LineFileDocs(Random random, string path)
    {
        this.path = path;
        this.random = new Random(random.NextInt());
        Open();
    }

    public LineFileDocs(Random random) : this(random, LuceneTestCase.TEST_LINE_DOCS_FILE)
    {
    }

    public virtual void Dispose()
    {
        lock (this)
        {
            IOUtils.Dispose(reader, threadDocs);
            reader = null;
        }
    }

    private long RandomSeekPos(Random random, long size)
    {
        if (random == null || size <= 3L)
        {
            return 0L;
        }
        else
        {
            return (random.NextLong() & long.MaxValue) % (size / 3);
        }
    }

    private void Open()
    {
        lock (this)
        {
            System.IO.Stream @is = GetType().GetResourceAsStream(path);
            // true if the InputStream is not already randomly seek'd after the if/else block below:
            bool needSkip;
            long size = 0L, seekTo = 0L;
            if (@is == null)
            {
                // if it's not in classpath, we load it as absolute filesystem path (e.g. Jenkins' home dir)
                System.IO.FileSystemInfo file = new DirectoryInfo(path);
                size = Files.Size(file);
                if (path.EndsWith(".gz", StringComparison.Ordinal))
                {
                    // if it is a gzip file, we need to use InputStream and seek to one of the pre-computed skip
                    // points:
                    @is = Files.NewInputStream(file);
                    needSkip = true;
                }
                else
                {
                    // file is not compressed: optimized seek using SeekableByteChannel
                    seekTo = RandomSeekPos(random, size);
                    SeekableByteChannel channel = Files.NewByteChannel(file);
                    if (LuceneTestCase.VERBOSE)
                    {
                        DummySystem.@out.Println("TEST: LineFileDocs: file seek to fp=" + seekTo + " on open");
                    }

                    channel.Position(seekTo);
                    @is = Channels.NewInputStream(channel);
                    // read until newline char, otherwise we may hit "java.nio.charset.MalformedInputException:
                    // Input length = 1"
                    // exception in readline() below, because we seek()ed part way through a multi-byte (in
                    // UTF-8)
                    // encoded
                    // unicode character:
                    if (seekTo > 0L)
                    {
                        int b;
                        do
                        {
                            b = @is.Read();
                        }
                        while (b >= 0 && b != 13 && b != 10);
                    }

                    needSkip = false;
                }
            }
            else
            {
                // if the file comes from Classpath:
                size = @is.Available();
                needSkip = true;
            }

            if (needSkip)
            {
                int index = path.LastIndexOf('.');
                if (index == -1)
                {
                    throw new ArgumentException("could not determine extension for path \"" + path + "\"");
                }

                // e.g. foo.txt --> foo.seek, foo.txt.gz --> foo.txt.seek
                string seekFilePath = path.SubstringFromTo(0, index) + ".seek";
                System.IO.Stream seekIS = GetType().GetResourceAsStream(seekFilePath);
                if (seekIS == null)
                {
                    seekIS = Files.NewInputStream(new DirectoryInfo(seekFilePath));
                }

                using (System.IO.StreamReader reader = new System.IO.StreamReader(seekIS, Encoding.UTF8))
                {
                    IList<long> skipPoints = new List<long>();
                    // explicitly insert implicit 0 as the first skip point:
                    skipPoints.Add(0L);
                    while (true)
                    {
                        string line = reader.ReadLine();
                        if (line == null)
                        {
                            break;
                        }

                        skipPoints.Add(long.Parse(line.Trim()));
                    }

                    seekTo = skipPoints[random.NextInt(skipPoints.Count)];
                    // dev-tools/scripts/create_line_file_docs.py ensures this is a "safe" skip point, and we
                    // can begin gunziping from here:
                    @is.Skip(seekTo);
                    @is = new GZIPInputStream(@is);
                    if (LuceneTestCase.VERBOSE)
                    {
                        DummySystem.@out.Println("TEST: LineFileDocs: stream skip to fp=" + seekTo + " on open");
                    }
                }
            }
            var decoder = Encoding.GetEncoding(Encoding.UTF8.CodePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
            //CharsetDecoder decoder = StandardCharsets.UTF_8.NewDecoder().OnMalformedInput(CodingErrorAction.REPORT).OnUnmappableCharacter(CodingErrorAction.REPORT);
            reader = new System.IO.StreamReader(@is, decoder,bufferSize: BUFFER_SIZE);
        }
    }

    public virtual void Reset()
    {
        lock (this)
        {
            reader.Dispose();
            reader = null;
            Open();
            id.Set(0);
        }
    }

    private static readonly char SEP = '\t';
    private sealed class DocState
    {
        internal readonly Lucene.Document.Document doc;
        internal readonly Lucene.Document.Field titleTokenized;
        internal readonly Lucene.Document.Field title;
        internal readonly Lucene.Document.Field body;
        internal readonly Lucene.Document.Field id;
        internal readonly Lucene.Document.Field idNum;
        internal readonly Lucene.Document.Field date;
        internal readonly Lucene.Document.Field pageViews;
        public DocState()
        {
            doc = new Lucene.Document.Document();
            title = new KeywordField("title", "", Field.Store.NO);
            doc.Add(title);
            FieldType ft = new FieldType(TextField.TYPE_STORED);
            ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
            ft.SetStoreTermVectors(true);
            ft.SetStoreTermVectorOffsets(true);
            ft.SetStoreTermVectorPositions(true);
            titleTokenized = new Lucene.Document.Field("titleTokenized", "", ft);
            doc.Add(titleTokenized);
            body = new Lucene.Document.Field("body", "", ft);
            doc.Add(body);
            id = new StringField("docid", "", Field.Store.YES);
            doc.Add(id);
            idNum = new IntField("docid_int", 0, Field.Store.NO);
            doc.Add(idNum);
            date = new StringField("date", "", Field.Store.YES);
            doc.Add(date);
            // A numeric DV field that can be used for DV updates
            pageViews = new NumericDocValuesField("page_views", 0L);
            doc.Add(pageViews);
        }
    }

    private readonly CloseableThreadLocal<DocState> threadDocs = new CloseableThreadLocal<DocState>();
    /// <summary>
    /// Note: Document instance is re-used per-thread
    /// </summary>
    public virtual Lucene.Document.Document NextDoc()
    {
        string line;
        lock (this)
        {
            line = reader.ReadLine();
            if (line == null)
            {
                // Always rewind at end:
                if (LuceneTestCase.VERBOSE)
                {
                    DummySystem.@out.Println("TEST: LineFileDocs: now rewind file...");
                }

                reader.Dispose();
                reader = null;
                Open();
                line = reader.ReadLine();
            }
        }

        DocState docState = threadDocs.Get();
        if (docState == null)
        {
            docState = new DocState();
            threadDocs.Set(docState);
        }

        int spot = line.IndexOf(SEP);
        if (spot == -1)
        {
            throw new Exception("line: [" + line + "] is in an invalid format !");
        }

        int spot2 = line.IndexOf(SEP, 1 + spot);
        if (spot2 == -1)
        {
            throw new Exception("line: [" + line + "] is in an invalid format !");
        }

        docState.body.SetStringValue(line.Substring(1 + spot2));
        string title = line.SubstringFromTo(0, spot);
        docState.title.SetStringValue(title);
        docState.titleTokenized.SetStringValue(title);
        docState.date.SetStringValue(line.SubstringFromTo(1 + spot, spot2));
        int i = id.GetAndIncrement();
        docState.id.SetStringValue(Convert.ToString(i));
        docState.idNum.SetIntValue(i);
        docState.pageViews.SetLongValue(random.NextInt(10000));
        if (random.NextInt(5) == 4)
        {
            // Make some sparse fields
            Lucene.Document.Document doc = new Lucene.Document.Document();
            foreach (IndexableField field in docState.doc)
            {
                doc.Add(field);
            }

            if (random.NextInt(3) == 1)
            {
                int x = random.NextInt(4);
                doc.Add(new IntPoint("docLength" + x, line.Length));
            }

            if (random.NextInt(3) == 1)
            {
                int x = random.NextInt(4);
                doc.Add(new IntPoint("docTitleLength" + x, title.Length));
            }

            if (random.NextInt(3) == 1)
            {
                int x = random.NextInt(4);
                doc.Add(new NumericDocValuesField("docLength" + x, line.Length));
            } // TODO: more random sparse fields here too
        }

        return docState.doc;
    }
}