using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.UHighlight;

public class TestDefaultPassageFormatter : LuceneTestCase
{
    public virtual void TestBasic()
    {
        string text = "Test customization & <div class=\"xy\">&quot;escaping&quot;</div> of this very formatter. Unrelated part. It's not very N/A!";
        // fabricate passages with matches to format
        Passage[] passages = new Passage[2];
        passages[0] = new Passage();
        passages[0].StartOffset = 0;
        passages[0].EndOffset = text.IndexOf('.') + 1;
        passages[0].AddMatch(text.IndexOf("very"), text.IndexOf("very") + 4, null, 2);
        passages[1] = new Passage();
        passages[1].StartOffset = text.IndexOf('.', passages[0].EndOffset + 1) + 2;
        passages[1].EndOffset = text.Length;
        passages[1].AddMatch(text.IndexOf("very", passages[0].EndOffset), text.IndexOf("very", passages[0].EndOffset) + 4, null, 2);

        // test default
        DefaultPassageFormatter formatter = new DefaultPassageFormatter();
        AssertEquals("Test customization & <div class=\"xy\">&quot;escaping&quot;</div> of this <b>very</b> formatter." + "... It's not <b>very</b> N/A!", formatter.Format(passages, text));

        // test customization and encoding
        formatter = new DefaultPassageFormatter("<u>", "</u>", "\u2026 ", true);
        AssertEquals("Test customization &amp; &lt;div class=&quot;xy&quot;&gt;&amp;quot;escaping&amp;quot;" + "&lt;&#x2F;div&gt; of this <u>very</u> formatter.\u2026 It&#x27;s not <u>very</u> N&#x2F;A!", formatter.Format(passages, text));
    }

    public virtual void TestOverlappingPassages()
    {
        string content = "Yin yang loooooooooong, yin gap yang yong";
        Passage[] passages = new Passage[1];
        passages[0] = new Passage();
        passages[0].StartOffset = 0;
        passages[0].EndOffset = 41;
        passages[0].Score = 5.93812F;
        passages[0].Score = 5.93812F;
        passages[0].AddMatch(0, 3, new BytesRef("yin"), 1);
        passages[0].AddMatch(0, 22, new BytesRef("yin yang loooooooooooong"), 1);
        passages[0].AddMatch(4, 8, new BytesRef("yang"), 1);
        passages[0].AddMatch(9, 22, new BytesRef("loooooooooong"), 1);
        passages[0].AddMatch(24, 27, new BytesRef("yin"), 1);
        passages[0].AddMatch(32, 36, new BytesRef("yang"), 1);

        // test default
        DefaultPassageFormatter formatter = new DefaultPassageFormatter();
        AssertEquals("<b>Yin yang loooooooooong</b>, <b>yin</b> gap <b>yang</b> yong", formatter.Format(passages, content));
    }

    public virtual void TestReversedStartOffsetOrder()
    {
        string content = "When indexing data in Solr, each document is composed of various fields. " + "A document essentially represents a single record, and each document typically contains a unique ID field.";

        Passage[] passages = new Passage[2];
        passages[0] = new Passage();
        passages[0].StartOffset = 73;
        passages[0].EndOffset = 179;
        passages[0].Score = 1.8846991F;
        passages[0].AddMatch(75, 83, new BytesRef("document"), 1);
        passages[0].AddMatch(133, 141, new BytesRef("document"), 1);

        passages[1] = new Passage();
        passages[1].StartOffset = 0;
        passages[1].EndOffset = 73;
        passages[1].Score = 1.5923802F;
        passages[1].AddMatch(33, 41, new BytesRef("document"), 1);

        DefaultPassageFormatter formatter = new DefaultPassageFormatter("<b>", "</b>", "\n", false);
        AssertEquals("A <b>document</b> essentially represents a single record, and each <b>document</b> typically contains a unique ID field.\n" + "When indexing data in Solr, each <b>document</b> is composed of various fields. ", formatter.Format(passages, content));
    }
}
