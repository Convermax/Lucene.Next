using System.Text;
using J2N;
using J2N.Text;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;

namespace Lucene.Analysis.Charfilter;

public class TestHTMLStripCharFilter : BaseTokenStreamTestCase
{
    private static Analyzer NewTestAnalyzer()
    {
        return new AnonymousAnalyzer();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false, IndexWriter.MAX_TERM_LENGTH / 2);
            return new TokenStreamComponents(tokenizer, tokenizer);
        }

        public override System.IO.TextReader InitReader(string fieldName, System.IO.TextReader reader)
        {
            return new HTMLStripCharFilter(reader);
        }
    }

    // this is some text  here is a  link  and another  link . This is an entity: & plus a <.  Here is
    // an &
    //
    public virtual void Test()
    {
        string html = "<div class=\"foo\">this is some text</div> here is a <a href=\"#bar\">link</a> and " + "another <a href=\"http://lucene.apache.org/\">link</a>. " + "This is an entity: &amp; plus a &lt;.  Here is an &. <!-- is a comment -->";
        string gold = "\nthis is some text\n here is a link and " + "another link. " + "This is an entity: & plus a <.  Here is an &. ";
        AssertHTMLStripsTo(html, gold, null);
    }

    // Some sanity checks, but not a full-fledged check
    public virtual void TestHTML()
    {
        System.IO.Stream stream = GetType().GetResourceAsStream("htmlStripReaderTest.html");
        HTMLStripCharFilter reader = new HTMLStripCharFilter(new System.IO.StreamReader(stream, Encoding.UTF8));
        StringBuilder builder = new StringBuilder();
        int ch = -1;
        while ((ch = reader.Read()) != -1)
        {
            builder.Append((char)(ch));
        }

        string str = builder.ToString();
        AssertTrue("Entity not properly escaped", str.IndexOf("&lt;") == -1); // there is one > in the text
        AssertTrue("Forrest should have been stripped out", str.IndexOf("forrest") == -1 && str.IndexOf("Forrest") == -1);
        AssertTrue("File should start with 'Welcome to Solr' after trimming", str.Trim().StartsWith("Welcome to Solr"));
        AssertTrue("File should start with 'Foundation.' after trimming", str.Trim().EndsWith("Foundation."));
    }

    public virtual void TestMSWord14GeneratedHTML()
    {
        System.IO.Stream stream = GetType().GetResourceAsStream("MS-Word 14 generated.htm");
        HTMLStripCharFilter reader = new HTMLStripCharFilter(new System.IO.StreamReader(stream, Encoding.UTF8));
        string gold = "This is a test";
        StringBuilder builder = new StringBuilder();
        int ch = 0;
        while ((ch = reader.Read()) != -1)
        {
            builder.Append((char)(ch));
        }

        // Compare trim()'d output to gold
        AssertEquals("'" + builder.ToString().Trim() + "' is not equal to '" + gold + "'", gold, builder.ToString().Trim());
    }

    public virtual void TestGamma()
    {
        AssertHTMLStripsTo("&Gamma;", "Γ", new HashSet<string>(DummyArrays.AsList("reserved")));
    }

    public virtual void TestEntities()
    {
        string test = "&nbsp; &lt;foo&gt; &Uuml;bermensch &#61; &Gamma; bar &#x393;";
        string gold = "  <foo> Übermensch = Γ bar Γ";
        AssertHTMLStripsTo(test, gold, new HashSet<string>(DummyArrays.AsList("reserved")));
    }

    public virtual void TestMoreEntities()
    {
        string test = "&nbsp; &lt;junk/&gt; &nbsp; &#33; &#64; and &#8217;";
        string gold = "  <junk/>   ! @ and ’";
        AssertHTMLStripsTo(test, gold, new HashSet<string>(DummyArrays.AsList("reserved")));
    }

    public virtual void TestReserved()
    {
        string test = "aaa bbb <reserved ccc=\"ddddd\"> eeee </reserved> ffff <reserved ggg=\"hhhh\"/> <other/>";
        HashSet<string> set = new HashSet<string>();
        set.Add("reserved");
        System.IO.TextReader reader = new HTMLStripCharFilter(new System.IO.StringReader(test), set);
        StringBuilder builder = new StringBuilder();
        int ch = 0;
        while ((ch = reader.Read()) != -1)
        {
            builder.Append((char)(ch));
        }

        string result = builder.ToString();
        // System.out.println("Result: " + result);
        AssertTrue("Escaped tag not preserved: " + result.IndexOf("reserved"), result.IndexOf("reserved") == 9);
        AssertTrue("Escaped tag not preserved: " + result.IndexOf("reserved", 15), result.IndexOf("reserved", 15) == 38);
        AssertTrue("Escaped tag not preserved: " + result.IndexOf("reserved", 41), result.IndexOf("reserved", 41) == 54);
        AssertTrue("Other tag should be removed", result.IndexOf("other") == -1);
    }

    public virtual void TestMalformedHTML()
    {
        string[] testGold = new[]
        {
            "a <a hr<ef=aa<a>> </close</a>",
            "a <a hr<ef=aa> </close",
            "<a href=http://dmoz.org/cgi-bin/add.cgi?where=/arts/\" class=lu style=\"font-size: 9px\" target=dmoz>Submit a Site</a>",
            "Submit a Site",
            "<a href=javascript:ioSwitch('p8','http://www.csmonitor.com/') title=expand id=e8 class=expanded rel=http://www.csmonitor.com/>Christian Science",
            "Christian Science",
            "<link rel=\"alternate\" type=\"application/rss+xml\" title=\"San Francisco \" 2008 RSS Feed\" href=\"http://2008.sf.wordcamp.org/feed/\" />",
            "\n",
            "<a href=\" http://www.surgery4was.happyhost.org/video-of-arthroscopic-knee-surgery symptoms.html, heat congestive heart failure <a href=\" http://www.symptoms1bad.happyhost.org/canine",
            "<a href=\" http://www.surgery4was.happyhost.org/video-of-arthroscopic-knee-surgery symptoms.html, heat congestive heart failure <a href=\" http://www.symptoms1bad.happyhost.org/canine",
            "<a href=\"http://ucblibraries.colorado.edu/how/index.htm\"class=\"pageNavAreaText\">",
            "",
            "<link title=\"^\\\" 21Sta's Blog\" rel=\"search\"  type=\"application/opensearchdescription+xml\"  href=\"http://21sta.com/blog/inc/opensearch.php\" />",
            "\n",
            "<a href=\"#postcomment\" title=\"\"Leave a comment\";\">?",
            "?",
            "<a href='/modern-furniture'   ' id='21txt' class='offtab'   onMouseout=\"this.className='offtab';  return true;\" onMouseover=\"this.className='ontab';  return true;\">",
            "",
            "<a href='http://alievi.wordpress.com/category/01-todos-posts/' style='font-size: 275%; padding: 1px; margin: 1px;' title='01 - Todos Post's (83)'>",
            "",
            "The <a href=<a href=\"http://www.advancedmd.com>medical\">http://www.advancedmd.com>medical</a> practice software</a>",
            "The <a href=http://www.advancedmd.com>medical practice software",
            "<a href=\"node/21426\" class=\"clipTitle2\" title=\"Levi.com/BMX 2008 Clip of the Week 29 \"Morgan Wade Leftover Clips\"\">Levi.com/BMX 2008 Clip of the Week 29...",
            "Levi.com/BMX 2008 Clip of the Week 29...",
            "<a href=\"printer_friendly.php?branch=&year=&submit=go&screen=\";\">Printer Friendly",
            "Printer Friendly",
            "<a href=#\" ondragstart=\"return false\" onclick=\"window.external.AddFavorite('http://www.amazingtextures.com', 'Amazing Textures');return false\" onmouseover=\"window.status='Add to Favorites';return true\">Add to Favorites",
            "Add to Favorites",
            "<a href=\"../at_home/at_home_search.html\"../_home/at_home_search.html\">At",
            "At",
            "E-mail: <a href=\"\"mailto:XXXXXX@example.com\" \">XXXXXX@example.com </a>",
            "E-mail: XXXXXX@example.com ",
            "<li class=\"farsi\"><a title=\"A'13?\" alt=\"A'13?\" href=\"http://www.america.gov/persian\" alt=\"\" name=\"A'13?\"A'13? title=\"A'13?\">A'13?</a></li>",
            "\nA'13?\n",
            "<li><a href=\"#28\" title=\"Hubert \"Geese\" Ausby\">Hubert \"Geese\" Ausby</a></li>",
            "\nHubert \"Geese\" Ausby\n",
            "<href=\"http://anbportal.com/mms/login.asp\">",
            "\n",
            "<a href=\"",
            "<a href=\"",
            "<a href=\">",
            "",
            "<a rel=\"nofollow\" href=\"http://anissanina31.skyrock.com/1895039493-Hi-tout-le-monde.html\" title=\" Hi, tout le monde !>#</a>",
            "#",
            "<a href=\"http://annunciharleydavidsonusate.myblog.it/\" title=\"Annunci Moto e Accessori Harley Davidson\" target=\"_blank\"><img src=\"http://annunciharleydavidsonusate.myblog.it/images/Antipixel.gif\" /></a>",
            "",
            "<a href=\"video/addvideo&v=120838887181\" onClick=\"return confirm('Are you sure you want  add this video to your profile? If it exists some video in your profile will be overlapped by this video!!')\" \" onmouseover=\"this.className='border2'\" onmouseout=\"this.className=''\">",
            "",
            "<a href=#Services & Support>",
            "",
            "<input type=\"image\" src=\"http://apologyindex.com/ThemeFiles/83401-72905/images/btn_search.gif\"value=\"Search\" name=\"Search\" alt=\"Search\" class=\"searchimage\" onclick=\"incom ='&sc=' + document.getElementById('sel').value ; var dt ='&dt=' + document.getElementById('dt').value; var searchKeyword = document.getElementById('q').value ; searchKeyword = searchKeyword.replace(/\\s/g,''); if (searchKeyword.length < 3){alert('Nothing to search. Search keyword should contain atleast 3 chars.'); return false; } var al='&al=' +  document.getElementById('advancedlink').style.display ;  document.location.href='http://apologyindex.com/search.aspx?q=' + document.getElementById('q').value + incom + dt + al;\" />",
            "",
            "<input type=\"image\" src=\"images/afbe.gif\" width=\"22\" height=\"22\"  hspace=\"4\" title=\"Add to Favorite\" alt=\"Add to Favorite\"onClick=\" if(window.sidebar){ window.sidebar.addPanel(document.title,location.href,''); }else if(window.external){ window.external.AddFavorite(location.href,document.title); }else if(window.opera&&window.print) { return true; }\">",
            "",
            "<area shape=\"rect\" coords=\"12,153,115,305\" href=\"http://statenislandtalk.com/v-web/gallery/Osmundsen-family\"Art's Norwegian Roots in Rogaland\">",
            "\n",
            "<a rel=\"nofollow\" href=\"http://arth26.skyrock.com/660188240-bonzai.html\" title=\"bonza>#",
            "#",
            "<a href=  >",
            "",
            "<ahref=http:..",
            "<ahref=http:..",
            "<ahref=http:..>",
            "\n",
            "<ahref=\"http://aseigo.bddf.ca/cms/1025\">A",
            "\nA",
            "<a href=\"javascript:calendar_window=window.open('/calendar.aspx?formname=frmCalendar.txtDate','calendar_window','width=154,height=188');calendar_window.focus()\">",
            "",
            "<a href=\"/applications/defenseaerospace/19+rackmounts\" title=\"19\" Rackmounts\">",
            "",
            "<a href=http://www.azimprimerie.fr/flash/backup/lewes-zip-code/savage-model-110-manual.html title=savage model 110 manual rel=dofollow>",
            "",
            "<a class=\"at\" name=\"Lamborghini  href=\"http://lamborghini.coolbegin.com\">Lamborghini /a>",
            "Lamborghini /a>",
            "<A href='newslink.php?news_link=http%3A%2F%2Fwww.worldnetdaily.com%2Findex.php%3Ffa%3DPAGE.view%26pageId%3D85729&news_title=Florida QB makes 'John 3:16' hottest Google search Tebow inscribed Bible reference on eye black for championship game' TARGET=_blank>",
            "",
            "<a href=/myspace !style='color:#993333'>",
            "",
            "<meta name=3DProgId content=3DExcel.Sheet>",
            "\n",
            "<link id=3D\"shLink\" href=3D\"PSABrKelly-BADMINTONCupResults08FINAL2008_09_19=_files/sheet004.htm\">",
            "\n",
            "<td bgcolor=3D\"#FFFFFF\" nowrap>",
            "\n",
            "<a href=\"http://basnect.info/usersearch/\"predicciones-mundiales-2009\".html\">\"predicciones mundiales 2009\"</a>",
            "\"predicciones mundiales 2009\"",
            "<a class=\"comment-link\" href=\"https://www.blogger.com/comment.g?blogID=19402125&postID=114070605958684588\"location.href=https://www.blogger.com/comment.g?blogID=19402125&postID=114070605958684588;>",
            "",
            "<a href = \"/videos/Bishop\"/\" title = \"click to see more Bishop\" videos\">Bishop\"</a>",
            "Bishop\"",
            "<a href=\"http://bhaa.ie/calendar/event.php?eid=20081203150127531\"\">BHAA Eircom 2 &amp; 5 miles CC combined start</a>",
            "BHAA Eircom 2 & 5 miles CC combined start",
            "<a href=\"http://people.tribe.net/wolfmana\" onClick='setClick(\"Application[tribe].Person[bb7df210-9dc0-478c-917f-436b896bcb79]\")'\" title=\"Mana\">",
            "",
            "<a  href=\"http://blog.edu-cyberpg.com/ct.ashx?id=6143c528-080c-4bb2-b765-5ec56c8256d3&url=http%3a%2f%2fwww.gsa.ac.uk%2fmackintoshsketchbook%2f\"\" eudora=\"autourl\">",
            "",
            "<input type=\"text\" value=\"<search here>\">",
            "",
            "<input type=\"text\" value=\"<search here\">",
            "",
            "<input type=\"text\" value=\"search here>\">",
            "",
            "<input type=\"text\" value=\"&lt;search here&gt;\" onFocus=\"this.value='<search here>'\">",
            "",
            "<![if ! IE]>\n<link href=\"http://i.deviantart.com/icons/favicon.png\" rel=\"shortcut icon\"/>\n<![endif]>",
            "\n\n\n",
            "<![if supportMisalignedColumns]>\n<tr height=0 style='display:none'>\n<td width=64 style='width:48pt'></td>\n</tr>\n<![endif]>",
            "\n\n\n\n\n\n\n\n"
        };
        for (int i = 0; i < testGold.Length; i += 2)
        {
            AssertHTMLStripsTo(testGold[i], testGold[i + 1], null);
        }
    }

    public virtual void TestBufferOverflow()
    {
        StringBuilder testBuilder = new StringBuilder(HTMLStripCharFilter.GetInitialBufferSize() + 50);
        testBuilder.Append("ah<?> ??????");
        AppendChars(testBuilder, HTMLStripCharFilter.GetInitialBufferSize() + 500);
        System.IO.TextReader reader = new HTMLStripCharFilter(new System.IO.StringReader(testBuilder.ToString())); // force the use of BufferedReader
        AssertHTMLStripsTo(reader, testBuilder.ToString(), null);
        testBuilder.SetLength(0);
        // comments
        testBuilder.Append("<!--");
        AppendChars(testBuilder, 3 * HTMLStripCharFilter.GetInitialBufferSize() + 500); // comments have two lookaheads
        testBuilder.Append("-->foo");
        string gold = "foo";
        AssertHTMLStripsTo(testBuilder.ToString(), gold, null);
        testBuilder.SetLength(0);
        testBuilder.Append("<?");
        AppendChars(testBuilder, HTMLStripCharFilter.GetInitialBufferSize() + 500);
        testBuilder.Append("?>");
        gold = "";
        AssertHTMLStripsTo(testBuilder.ToString(), gold, null);
        testBuilder.SetLength(0);
        testBuilder.Append("<b ");
        AppendChars(testBuilder, HTMLStripCharFilter.GetInitialBufferSize() + 500);
        testBuilder.Append("/>");
        gold = "";
        AssertHTMLStripsTo(testBuilder.ToString(), gold, null);
    }

    private void AppendChars(StringBuilder testBuilder, int numChars)
    {
        int i1 = numChars / 2;
        for (int i = 0; i < i1; i++)
        {
            testBuilder.Append('a').Append(' '); // tack on enough to go beyond the mark readahead limit, since <?> makes
                                                 // HTMLStripCharFilter think it is a processing instruction
        }
    }

    public virtual void TestMarkupAcrossRefillBoundary()
    {
        string[] snippets =
        {
            "x &amp; &#x1F600; &#128512; &lt;y&gt; &nbsp;&bogus; z",
            "x \uD83D\uDE00 <b>bold</b>\uD83D\uDE00<i \uD83D\uDE00='\uD83D\uDE00'>i</i> z",
            "x <!-- a comment -- with -- dashes --> <p>para</p> <br/> z",
            "x <a href=\"h\" title='t'>link</a> <foo bar=baz\n qux> <?pi x?> z",
            "x <![CDATA[ <kept> & ]]> <script>a<b</script><style>p{}</style> z",
            "x < y &amp &#xZZ; &#; <b </ <!-- z",
        };
        AssertEquals("x & \uD83D\uDE00 \uD83D\uDE00 <y>  &bogus; z", Strip(snippets[0]));
        AssertEquals("x  \npara\n \n z", Strip(snippets[2]));
        int boundary = HTMLStripCharFilter.GetInitialBufferSize();
        foreach (string snippet in snippets)
        {
            string expected = Strip(snippet);
            int[] expectedOffsets = CorrectedOffsets(snippet, expected.Length);
            for (int prefixLength = boundary - snippet.Length - 2;
                prefixLength <= boundary + 2;
                prefixLength++)
            {
                StringBuilder prefix = new StringBuilder();
                while (prefix.Length < prefixLength)
                {
                    prefix.Append(prefix.Length % 8 == 7 ? ' ' : 'p');
                }
                string input = prefix.ToString() + snippet;
                HTMLStripCharFilter filter = new HTMLStripCharFilter(new System.IO.StringReader(input));
                string actual = ReadAll(filter);
                AssertEquals("prefixLength=" + prefixLength, prefix.ToString() + expected, actual);
                for (int i = 0; i <= expected.Length; i++)
                {
                    AssertEquals(
                        "prefixLength=" + prefixLength + " offset=" + i,
                        prefixLength + expectedOffsets[i],
                        filter.CorrectOffset(prefixLength + i));
                }
                filter.Dispose();
            }
        }
    }

    public virtual void TestLoneTrailingHighSurrogate()
    {
        string input = "hello world\uD83D";
        AssertEquals(input, Strip(input));
    }

    /// <summary>
    /// A reader may return fewer chars than asked for. Here, a short read leaves a single free slot in
    /// the scanner buffer while a tag is still being matched, and the next char to read is a high
    /// surrogate.
    /// </summary>
    public virtual void TestHighSurrogateAfterShortRead()
    {
        int bufferSize = HTMLStripCharFilter.GetInitialBufferSize();
        StringBuilder sb = new StringBuilder("<s kflrgx ");
        int firstRead = sb.Length;
        // The scanner consumes "<s" and moves the remaining 8 chars to the start of its buffer.
        int secondRead = bufferSize - (firstRead - 2) - 1;
        while (sb.Length < firstRead + secondRead)
        {
            sb.Append(sb.Length % 7 == 0 ? ' ' : 'a');
        }

        sb.Append("\uD83D\uDE00 tail> end");
        string input = sb.ToString();
        System.IO.TextReader shortReads = new AnonymousFilterReader(firstRead, secondRead, input);
        using (HTMLStripCharFilter filter = new HTMLStripCharFilter(shortReads))
        {
            AssertEquals(" end", ReadAll(filter));
        }
    }

    private sealed class AnonymousFilterReader(int firstRead, int secondRead, string input) : System.IO.StringReader(input)
    {
        private int call;

        public override int Read(char[] cbuf, int off, int len)
        {
            call++;
            if (call == 1)
            {
                len = Math.Min(len, firstRead);
            }
            else if (call == 2)
            {
                len = Math.Min(len, secondRead);
            }

            return base.Read(cbuf, off, len);
        }
    }

    private static string Strip(string input)
    {
        using (HTMLStripCharFilter filter = new HTMLStripCharFilter(new System.IO.StringReader(input)))
        {
            return ReadAll(filter);
        }
    }

    private static int[] CorrectedOffsets(string input, int outputLength)
    {
        using (HTMLStripCharFilter filter = new HTMLStripCharFilter(new System.IO.StringReader(input)))
        {
            ReadAll(filter);
            int[] offsets = new int[outputLength + 1];
            for (int i = 0; i <= outputLength; i++)
            {
                offsets[i] = filter.CorrectOffset(i);
            }
            return offsets;
        }
    }

    private static string ReadAll(System.IO.TextReader reader)
    {
        StringBuilder builder = new StringBuilder();
        char[] buffer = new char[37];
        int n;
        while ((n = reader.Read(buffer, 0, buffer.Length)) > 0)
        {
            builder.Append(buffer, 0, n);
        }
        return builder.ToString();
    }

    public virtual void TestComment()
    {
        string test = "<!--- three dashes, still a valid comment ---> ";
        string gold = " ";
        AssertHTMLStripsTo(test, gold, null);
        // should not be recognized as a comment
        test = "<! -- blah > ";
        gold = " ";
        AssertHTMLStripsTo(test, gold, null);
        StringBuilder testBuilder = new StringBuilder("<!--");
        AppendChars(testBuilder, TestUtil.NextInt(Random(), 0, 1000));
        gold = "";
        AssertHTMLStripsTo(testBuilder.ToString(), gold, null);
    }

    public virtual void DoTestOffsets(string @in)
    {
        HTMLStripCharFilter reader = new HTMLStripCharFilter(new System.IO.StringReader(@in));
        int ch = 0;
        // offset in the reader
        int off = 0;
        // offset in the original string
        int strOff = -1;
        while ((ch = reader.Read()) != -1)
        {
            int correctedOff = reader.CorrectOffset(off);
            if (ch == 'X')
            {
                strOff = @in.IndexOf('X', strOff + 1);
                AssertEquals(strOff, correctedOff);
            }

            off++;
        }
    }

    public virtual void TestOffsets()
    {
        //    doTestOffsets("hello X how X are you");
        DoTestOffsets("hello <p> X<p> how <p>X are you");
        DoTestOffsets("X &amp; X &#40; X &lt; &gt; X");
        // test backtracking
        DoTestOffsets("X < &zz >X &# < X > < &l > &g < X");
    }

    internal static void AssertLegalOffsets(string @in)
    {
        int length = @in.Length;
        HTMLStripCharFilter reader = new HTMLStripCharFilter(new System.IO.StringReader(@in));
        int off = 0;
        while (reader.Read() != -1)
        {
            int correction = reader.CorrectOffset(off);
            AssertTrue("invalid offset correction: " + off + "->" + correction + " for doc of length: " + length, correction <= length);
            off++;
        }
    }

    public virtual void TestLegalOffsets()
    {
        AssertLegalOffsets("hello world");
        AssertLegalOffsets("hello &#x world");
    }

    public virtual void TestRandom()
    {
        int numRounds = RANDOM_MULTIPLIER * 1000;
        Analyzer a = NewTestAnalyzer();
        CheckRandomData(Random(), a, numRounds);
        a.Dispose();
    }

    public virtual void TestRandomHugeStrings()
    {
        int numRounds = RANDOM_MULTIPLIER * 100;
        Analyzer a = NewTestAnalyzer();
        CheckRandomData(Random(), a, numRounds, 8192);
        a.Dispose();
    }

    public virtual void TestCloseBR()
    {
        Analyzer a = NewTestAnalyzer();
        CheckAnalysisConsistency(Random(), a, Random().NextBoolean(), " Secretary)</br> [[M");
        a.Dispose();
    }

    public virtual void TestServerSideIncludes()
    {
        string test = "one<img src=\"image.png\"\n" + " alt =  \"Alt: <!--#echo var='${IMAGE_CAPTION:<!--comment-->\\'Comment\\'}'  -->\"\n\n" + " title=\"Title: <!--#echo var=\"IMAGE_CAPTION\"-->\">two";
        string gold = "onetwo";
        AssertHTMLStripsTo(test, gold, null);
        test = "one<script><!-- <!--#config comment=\"<!-- \\\"comment\\\"-->\"--> --></script>two";
        gold = "one\ntwo";
        AssertHTMLStripsTo(test, gold, null);
    }

    public virtual void TestScriptQuotes()
    {
        string test = "one<script attr= bare><!-- action('<!-- comment -->', \"\\\"-->\\\"\"); --></script>two";
        string gold = "one\ntwo";
        AssertHTMLStripsTo(test, gold, null);
        test = "hello<script><!-- f('<!--internal--></script>'); --></script>";
        gold = "hello\n";
        AssertHTMLStripsTo(test, gold, null);
    }

    public virtual void TestEscapeScript()
    {
        string test = "one<script no-value-attr>callSomeMethod();</script>two";
        string gold = "one<script no-value-attr></script>two";
        HashSet<string> escapedTags = new HashSet<string>(DummyArrays.AsList("SCRIPT"));
        AssertHTMLStripsTo(test, gold, escapedTags);
    }

    public virtual void TestStyle()
    {
        string test = "one<style type=\"text/css\">\n" + "<!--\n" + "@import url('http://www.lasletrasdecanciones.com/css.css');\n" + "-->\n" + "</style>two";
        string gold = "one\ntwo";
        AssertHTMLStripsTo(test, gold, null);
    }

    public virtual void TestEscapeStyle()
    {
        string test = "one<style type=\"text/css\"> body,font,a { font-family:arial; } </style>two";
        string gold = "one<style type=\"text/css\"></style>two";
        HashSet<string> escapedTags = new HashSet<string>(DummyArrays.AsList("STYLE"));
        AssertHTMLStripsTo(test, gold, escapedTags);
    }

    public virtual void TestBR()
    {
        string[] testGold = new[]
        {
            "one<BR />two<br>three",
            "one\ntwo\nthree",
            "one<BR some stuff here too>two</BR>",
            "one\ntwo\n"
        };
        for (int i = 0; i < testGold.Length; i += 2)
        {
            AssertHTMLStripsTo(testGold[i], testGold[i + 1], null);
        }
    }

    public virtual void TestEscapeBR()
    {
        string test = "one<BR class='whatever'>two</\nBR\n>";
        string gold = "one<BR class='whatever'>two</\nBR\n>";
        HashSet<string> escapedTags = new HashSet<string>(DummyArrays.AsList("BR"));
        AssertHTMLStripsTo(test, gold, escapedTags);
    }

    public virtual void TestInlineTagsNoSpace()
    {
        string test = "one<sPAn class=\"invisible\">two<sup>2<sup>e</sup></sup>.</SpaN>three";
        string gold = "onetwo2e.three";
        AssertHTMLStripsTo(test, gold, null);
    }

    public virtual void TestCDATA()
    {
        int maxNumElems = 100;
        string randomHtmlishString1 = TestUtil.RandomHtmlishString(Random(), maxNumElems).Replace('>', ' ').ReplaceFirst("^--", "__");
        string closedAngleBangNonCDATA = "<!" + randomHtmlishString1 + "-[CDATA[&]]>";
        // Don't create a comment (disallow "<!--") and don't include a closing ">"
        string randomHtmlishString2 = TestUtil.RandomHtmlishString(Random(), maxNumElems).Replace('>', ' ').ReplaceFirst("^--", "__");
        string unclosedAngleBangNonCDATA = "<!" + randomHtmlishString2 + "-[CDATA[";
        string[] testGold = new[]
        {
            "one<![CDATA[<one><two>three<four></four></two></one>]]>two",
            "one<one><two>three<four></four></two></one>two",
            "one<![CDATA[two<![CDATA[three]]]]><![CDATA[>four]]>five",
            "onetwo<![CDATA[three]]>fourfive",
            "<! [CDATA[&]]>",
            "",
            "<! [CDATA[&] ] >",
            "",
            "<! [CDATA[&]]",
            "<! [CDATA[&]]",
            "<! [CDATA[&]]>",
            "",
            "<! [CDATA[&] ] >",
            "",
            "<! [CDATA[&] ] ",
            "<! [CDATA[&] ] ",
            closedAngleBangNonCDATA,
            "",
            "<![CDATA[",
            "",
            "<![CDATA[<br>",
            "<br>",
            "<![CDATA[<br>]]",
            "<br>]]",
            "<![CDATA[<br>]]>",
            "<br>",
            "<![CDATA[<br>] ] >",
            "<br>] ] >",
            "<![CDATA[<br>] ] >",
            "<br>] ] >",
            "<! [CDATA[",
            "<! [CDATA[",
            unclosedAngleBangNonCDATA,
            unclosedAngleBangNonCDATA
        };
        for (int i = 0; i < testGold.Length; i += 2)
        {
            AssertHTMLStripsTo(testGold[i], testGold[i + 1], null);
        }
    }

    public virtual void TestUnclosedAngleBang()
    {
        AssertHTMLStripsTo("<![endif]", "<![endif]", null);
    }

    public virtual void TestUppercaseCharacterEntityVariants()
    {
        string test = " &QUOT;-&COPY;&GT;>&LT;<&REG;&AMP;";
        string gold = " \"-©>><<®&";
        AssertHTMLStripsTo(test, gold, null);
    }

    public virtual void TestMSWordMalformedProcessingInstruction()
    {
        string test = "one<?xml:namespace prefix = o ns = \"urn:schemas-microsoft-com:office:office\" />two";
        string gold = "onetwo";
        AssertHTMLStripsTo(test, gold, null);
    }

    public virtual void TestSupplementaryCharsInTags()
    {
        string test = "one<𩬅艱鍟䇹愯瀛>two<瀛愯𩬅>three 瀛愯𩬅</瀛愯𩬅>four</𩬅艱鍟䇹愯瀛>five<𠀀𠀀>six<𠀀𠀀/>seven";
        string gold = "one\ntwo\nthree 瀛愯𩬅\nfour\nfive\nsix\nseven";
        AssertHTMLStripsTo(test, gold, null);
    }

    public virtual void TestRandomBrokenHTML()
    {
        int maxNumElements = 10000;
        string text = TestUtil.RandomHtmlishString(Random(), maxNumElements);
        Analyzer a = NewTestAnalyzer();
        CheckAnalysisConsistency(Random(), a, Random().NextBoolean(), text);
        a.Dispose();
    }

    public virtual void TestRandomText()
    {
        StringBuilder text = new StringBuilder();
        int minNumWords = 10;
        int maxNumWords = 10000;
        int minWordLength = 3;
        int maxWordLength = 20;
        int numWords = TestUtil.NextInt(Random(), minNumWords, maxNumWords);
        switch (TestUtil.NextInt(Random(), 0, 4))
        {
            case 0:
                {
                    for (int wordNum = 0; wordNum < numWords; ++wordNum)
                    {
                        text.Append(TestUtil.RandomUnicodeString(Random(), maxWordLength));
                        text.Append(' ');
                    }

                    break;
                }

            case 1:
                {
                    for (int wordNum = 0; wordNum < numWords; ++wordNum)
                    {
                        text.Append(TestUtil.RandomRealisticUnicodeString(Random(), minWordLength, maxWordLength));
                        text.Append(' ');
                    }

                    break;
                }

            default:
                {
                    // ASCII 50% of the time
                    for (int wordNum = 0; wordNum < numWords; ++wordNum)
                    {
                        text.Append(TestUtil.RandomSimpleString(Random()));
                        text.Append(' ');
                    }
                }

                break;
        }

        System.IO.TextReader reader = new HTMLStripCharFilter(new System.IO.StringReader(text.ToString()));
        while (reader.Read() != -1)
        {
        }
    }

    public virtual void TestUTF16Surrogates()
    {
        Analyzer analyzer = NewTestAnalyzer();
        // Paired surrogates
        AssertAnalyzesTo(analyzer, " one two &#xD86C;&#XdC01;three", new string[] { "one", "two", "𫀁three" });
        AssertAnalyzesTo(analyzer, " &#55404;&#XdC01;", new string[] { "𫀁" });
        AssertAnalyzesTo(analyzer, " &#xD86C;&#56321;", new string[] { "𫀁" });
        AssertAnalyzesTo(analyzer, " &#55404;&#56321;", new string[] { "𫀁" });
        // Improperly paired surrogates
        AssertAnalyzesTo(analyzer, " &#55404;&#57999;", new string[] { "�" });
        AssertAnalyzesTo(analyzer, " &#xD86C;&#57999;", new string[] { "�" });
        AssertAnalyzesTo(analyzer, " &#55002;&#XdC01;", new string[] { "훚�" });
        AssertAnalyzesTo(analyzer, " &#55002;&#56321;", new string[] { "훚�" });
        // Unpaired high surrogates
        AssertAnalyzesTo(analyzer, " &#Xd921;", new string[] { "�" });
        AssertAnalyzesTo(analyzer, " &#Xd921", new string[] { "�" });
        AssertAnalyzesTo(analyzer, " &#Xd921<br>", new string[] { "&#Xd921" });
        AssertAnalyzesTo(analyzer, " &#55528;", new string[] { "�" });
        AssertAnalyzesTo(analyzer, " &#55528", new string[] { "�" });
        AssertAnalyzesTo(analyzer, " &#55528<br>", new string[] { "&#55528" });
        // Unpaired low surrogates
        AssertAnalyzesTo(analyzer, " &#xdfdb;", new string[] { "�" });
        AssertAnalyzesTo(analyzer, " &#xdfdb", new string[] { "�" });
        AssertAnalyzesTo(analyzer, " &#xdfdb<br>", new string[] { "&#xdfdb" });
        AssertAnalyzesTo(analyzer, " &#57209;", new string[] { "�" });
        AssertAnalyzesTo(analyzer, " &#57209", new string[] { "�" });
        AssertAnalyzesTo(analyzer, " &#57209<br>", new string[] { "&#57209" });
        analyzer.Dispose();
    }

    /// <summary>
    /// Test that attributes with {@code '>'} or {@code '< ' } characters  are  parsed  correctly.
    /// </summary>
    /// <exception cref = "IOException">on IO error</exception>
    /// <remarks>@see<a href="https://github.com/apache/lucene/issues/11556">GITHUB#11556</a></remarks>
    public virtual void TestForIssue10520()
    {
        string test = "<!DOCTYPE html><html lang=\"en\"><head><title>Test</title></head><body><p class=\"foo>bar\" id=\"baz\">Some text.</p></body></html>";
        System.IO.TextReader reader = new System.IO.StringReader(test);
        HTMLStripCharFilter filter = new HTMLStripCharFilter(reader);
        System.IO.StringWriter result = new System.IO.StringWriter();
        filter.TransferTo(result);
        AssertEquals("Test\n\n\n\nSome text.", result.ToString().Trim());
    }

    public virtual void TestForIssue10520Regression()
    {
        string test = "<!DOCTYPE html><html lang=\"en\"><head><title>Test</title></head><a href=\"https://www.somewhere.com?data=\">a link</a> some text <a href=\"https://www.elsewhere.com\">another link</a></html>";
        System.IO.TextReader reader = new System.IO.StringReader(test);
        HTMLStripCharFilter filter = new HTMLStripCharFilter(reader);
        System.IO.StringWriter result = new System.IO.StringWriter();
        filter.TransferTo(result);
        AssertEquals("Test\n\na link some text another link", result.ToString().Trim());
    }

    public virtual void TestEqualsAtEndOfAttributeBug()
    {
        // Input: The first tag's attribute ends with =" followed by >
        string input = "<a href=\"https://www.example.com/?test=\">example</a> this gets discarded <a href=\"next\">example2</a>";
        System.IO.TextReader reader = new HTMLStripCharFilter(new System.IO.StringReader(input));
        StringBuilder sb = new StringBuilder();
        char[] buffer = new char[1024];
        int len;
        while ((len = reader.Read(buffer)) > 0)
        {
            sb.Append(buffer, 0, len);
        }

        string actual = sb.ToString().Trim().ReplaceAll("\\s+", " ");
        // This fails because the output is just "example2"
        AssertEquals("example this gets discarded example2", actual);
    }

    public virtual void TestSingleQuoteEqualsAtEndOfAttributeBug()
    {
        // Input: The first tag's attribute ends with =' followed by >
        string input = "<a href='https://www.example.com/?test='>example</a> this gets discarded <a href='next'>example2</a>";
        System.IO.TextReader reader = new HTMLStripCharFilter(new System.IO.StringReader(input));
        StringBuilder sb = new StringBuilder();
        char[] buffer = new char[1024];
        int len;
        while ((len = reader.Read(buffer)) > 0)
        {
            sb.Append(buffer, 0, len);
        }

        string actual = sb.ToString().Trim().ReplaceAll("\\s+", " ");
        AssertEquals("example this gets discarded example2", actual);
    }

    public virtual void TestSpaceAfterEquals()
    {
        string input = "<a href=\"https://www.example.com/?test= \">example</a> this gets discarded <a href=\"next\">example2</a>";
        System.IO.TextReader reader = new HTMLStripCharFilter(new System.IO.StringReader(input));
        StringBuilder sb = new StringBuilder();
        char[] buffer = new char[1024];
        int len;
        while ((len = reader.Read(buffer)) > 0)
        {
            sb.Append(buffer, 0, len);
        }

        string actual = sb.ToString().Trim().ReplaceAll("\\s+", " ");
        AssertEquals("example this gets discarded example2", actual);
    }

    public static void AssertHTMLStripsTo(string input, string gold, HashSet<string> escapedTags)
    {
        AssertHTMLStripsTo(new System.IO.StringReader(input), gold, escapedTags);
    }

    public static void AssertHTMLStripsTo(System.IO.TextReader input, string gold, HashSet<string> escapedTags)
    {
        HTMLStripCharFilter reader;
        if (null == escapedTags)
        {
            reader = new HTMLStripCharFilter(input);
        }
        else
        {
            reader = new HTMLStripCharFilter(input, escapedTags);
        }

        int ch = 0;
        StringBuilder builder = new StringBuilder();
        try
        {
            while ((ch = reader.Read()) != -1)
            {
                builder.Append((char)(ch));
            }
        }
        catch (Exception e)
        {
            if (gold.ContentEquals(builder))
            {
                throw;
            }

            throw new Exception("('" + builder.ToString() + "' is not equal to '" + gold + "').  " + e.GetMessage(), e);
        }

        AssertEquals("'" + builder.ToString() + "' is not equal to '" + gold + "'", gold, builder.ToString());
    }
}
