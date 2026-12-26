using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace Lucene.Analysis.Compound.Hyphenation;

/// <summary>
/// <para>
/// A SAX document handler to read and parse hyphenation patterns from a XML file.
/// </para>
/// <para>
/// This class has been taken from the Apache FOP project (http://xmlgraphics.apache.org/fop/).
/// They have been slightly modified.
/// </para>
/// </summary>
public class PatternParser
{
    internal int currElement;
    internal IPatternConsumer consumer;
    internal StringBuilder token;
    internal List<object> exception;
    internal char hyphenChar;
    internal string errMsg;
    internal const int ElemClasses = 1;
    internal const int ElemExceptions = 2;
    internal const int ElemPatterns = 3;
    internal const int ElemHyphen = 4;
    public PatternParser()
    {
        token = new StringBuilder();
        // default
        hyphenChar = '-';
    }

    public PatternParser(IPatternConsumer consumer) : this()
    {
        this.consumer = consumer;
    }

    public virtual void SetConsumer(IPatternConsumer consumer)
    {
        this.consumer = consumer;
    }

    /// <summary>
    /// Parses a hyphenation pattern file.
    /// </summary>
    /// <param name="filename">the filename</param>
    /// <exception cref="IOException">In case of an exception while parsing</exception>
    public virtual void Parse(string filename)
    {
        Parse(new InputSource(filename));
    }

    /// <summary>
    /// Parses a hyphenation pattern file.
    /// </summary>
    /// <param name="source">the InputSource for the file</param>
    /// <exception cref="IOException">In case of an exception while parsing</exception>
    public virtual void Parse(InputSource source)
    {
        XmlReaderSettings settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Parse,
            XmlResolver = new PatternEntityResolver(),
            ValidationType = ValidationType.None,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true
        };

        Stream? ownedStream = null;
        StreamReader? ownedReader = null;
        try
        {
            string baseUri = source.SystemId ?? "";
            XmlReader reader;
            if (source.CharacterStream is TextReader charStream)
            {
                reader = XmlReader.Create(charStream, settings, baseUri);
            }
            else if (source.ByteStream is Stream byteStream)
            {
                if (!string.IsNullOrEmpty(source.Encoding))
                {
                    ownedReader = new StreamReader(byteStream, Charset.ForName(source.Encoding!), detectEncodingFromByteOrderMarks: true, leaveOpen: true);
                    reader = XmlReader.Create(ownedReader, settings, baseUri);
                }
                else
                {
                    ownedReader = OpenDeclared(byteStream);
                    reader = XmlReader.Create(ownedReader, settings, baseUri);
                }
            }
            else if (source.SystemId is string sysId)
            {
                string path = Uri.TryCreate(sysId, UriKind.Absolute, out Uri? uri) && uri.IsFile ? uri.LocalPath : sysId;
                ownedStream = File.OpenRead(path);
                ownedReader = OpenDeclared(ownedStream);
                reader = XmlReader.Create(ownedReader, settings, sysId);
            }
            else
            {
                throw new IOException("Empty InputSource");
            }

            using (reader)
            {
                while (reader.Read())
                {
                    ParseNode(reader);
                }
            }
        }
        catch (SAXException e)
        {
            throw new IOException(e.Message, e);
        }
        catch (XmlException e)
        {
            if (e.InnerException is SAXException sax)
            {
                throw new IOException(sax.Message, sax);
            }

            throw new IOException(e.Message, new SAXException(e.Message, e));
        }
        finally
        {
            ownedReader?.Dispose();
            ownedStream?.Dispose();
        }
    }

    /// <summary>
    /// Reads a file in the character set that its first line declares, as Java's parser does. <see cref="XmlReader"/> does not find the old code pages.
    /// </summary>
    private static StreamReader OpenDeclared(Stream stream)
    {
        MemoryStream file = new MemoryStream();
        stream.CopyTo(file);
        string start = Encoding.Latin1.GetString(file.GetBuffer(), 0, (int)Math.Min(file.Length, 200));
        Match declared = Regex.Match(start, "^<\\?xml[^>]*\\sencoding\\s*=\\s*[\"']([^\"']+)[\"']", RegexOptions.CultureInvariant);
        file.Position = 0;
        return new StreamReader(file, declared.Success ? Charset.ForName(declared.Groups[1].Value) : Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
    }

    private void ParseNode(XmlReader node)
    {
        switch (node.NodeType)
        {
            case XmlNodeType.Element:
                string uri = node.NamespaceURI;
                string local = node.LocalName;
                string raw = node.Name;
                bool isEmpty = node.IsEmptyElement;
                Dictionary<string, string> attrs = new Dictionary<string, string>();
                if (node.HasAttributes)
                {
                    for (int i = 0; i < node.AttributeCount; i++)
                    {
                        node.MoveToAttribute(i);
                        attrs[node.Name] = node.Value;
                    }
                    node.MoveToElement();
                }

                StartElement(uri, local, raw, attrs);
                if (isEmpty)
                {
                    EndElement(uri, local, raw);
                }
                break;

            case XmlNodeType.Text:
            case XmlNodeType.CDATA:
            case XmlNodeType.Whitespace:
            case XmlNodeType.SignificantWhitespace:
                char[] chars = node.Value.ToCharArray();
                Characters(chars, 0, chars.Length);
                break;

            case XmlNodeType.EndElement:
                EndElement(node.NamespaceURI, node.LocalName, node.Name);
                break;
        }
    }

    private sealed class PatternEntityResolver : XmlUrlResolver
    {
        private static readonly Uri DtdUri = new Uri("urn:lucene:hyphenation.dtd");
        private static readonly Regex DtdRegex = new Regex("(?i).*\\bhyphenation\\.dtd\\b.*");

        public override Uri ResolveUri(Uri? baseUri, string? relativeUri)
        {
            if (relativeUri != null && DtdRegex.IsMatch(relativeUri))
            {
                return DtdUri;
            }

            return base.ResolveUri(baseUri, relativeUri);
        }

        public override object GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn)
        {
            if (absoluteUri == DtdUri)
            {
                return typeof(PatternParser).GetResourceAsStream("hyphenation.dtd")
                    ?? throw new IOException("Missing embedded hyphenation.dtd");
            }

            throw new SAXException(String.Format(Locale.English, "External Entity resolving unsupported:  publicId=\"{0}\" systemId=\"{1}\"", null, absoluteUri?.AbsoluteUri));
        }
    }

    protected virtual string ReadToken(StringBuilder chars)
    {
        string word;
        bool space = false;
        int i;
        for (i = 0; i < chars.Length; i++)
        {
            if (char.IsWhiteSpace(chars.CharAt(i)))
            {
                space = true;
            }
            else
            {
                break;
            }
        }

        if (space)
        {
            // chars.delete(0,i);
            for (int counter = i; counter < chars.Length; counter++)
            {
                chars.SetCharAt(counter - i, chars.CharAt(counter));
            }

            chars.Length = chars.Length - i;
            if (token.Length > 0)
            {
                word = token.ToString();
                token.Length = 0;
                return word;
            }
        }

        space = false;
        for (i = 0; i < chars.Length; i++)
        {
            if (char.IsWhiteSpace(chars.CharAt(i)))
            {
                space = true;
                break;
            }
        }

        token.Append(chars, 0, i);
        // chars.delete(0,i);
        for (int counter = i; counter < chars.Length; counter++)
        {
            chars.SetCharAt(counter - i, chars.CharAt(counter));
        }

        chars.Length = chars.Length - i;
        if (space)
        {
            word = token.ToString();
            token.Length = 0;
            return word;
        }

        token.Append(chars);
        return null;
    }

    protected static string GetPattern(string word)
    {
        StringBuilder pat = new StringBuilder();
        int len = word.Length;
        for (int i = 0; i < len; i++)
        {
            if (!Character.IsDigit(word.CharAt(i)))
            {
                pat.Append(word.CharAt(i));
            }
        }

        return pat.ToString();
    }

    protected virtual List<object> NormalizeException(List<object> ex)
    {
        List<object> res = new List<object>();
        for (int i = 0; i < ex.Count; i++)
        {
            object item = ex[i];
            if (item is string str)
            {
                StringBuilder buf = new StringBuilder();
                for (int j = 0; j < str.Length; j++)
                {
                    char c = str.CharAt(j);
                    if (c != hyphenChar)
                    {
                        buf.Append(c);
                    }
                    else
                    {
                        res.Add(buf.ToString());
                        buf.Length = 0;
                        char[] h = new char[1];
                        h[0] = hyphenChar;
                        // we use here hyphenChar which is not necessarily
                        // the one to be printed
                        res.Add(new Hyphen(new string(h), null, null));
                    }
                }

                if (buf.Length > 0)
                {
                    res.Add(buf.ToString());
                }
            }
            else
            {
                res.Add(item);
            }
        }

        return res;
    }

    protected virtual string GetExceptionWord(List<object> ex)
    {
        StringBuilder res = new StringBuilder();
        for (int i = 0; i < ex.Count; i++)
        {
            object item = ex[i];
            if (item is string s)
            {
                res.Append(s);
            }
            else
            {
                if (((Hyphen)item).NoBreak != null)
                {
                    res.Append(((Hyphen)item).NoBreak);
                }
            }
        }

        return res.ToString();
    }

    protected static string GetInterletterValues(string pat)
    {
        StringBuilder il = new StringBuilder();
        // add dummy letter to serve as sentinel
        string word = pat + "a";
        int len = word.Length;
        for (int i = 0; i < len; i++)
        {
            char c = word.CharAt(i);
            if (Character.IsDigit(c))
            {
                il.Append(c);
                i++;
            }
            else
            {
                il.Append('0');
            }
        }

        return il.ToString();
    }

    //
    // EntityResolver methods
    //
    public virtual InputSource ResolveEntity(string? publicId, string? systemId)
    {
        // supply the internal hyphenation.dtd if possible
        if ((systemId != null && new Regex("(?i).*\\bhyphenation\\.dtd\\b.*").IsMatch(systemId)) || "hyphenation-info".Equals(publicId))
        {
            // System.out.println(this.getClass().getResource("hyphenation.dtd").toExternalForm());
            return new InputSource(typeof(PatternParser).GetResourceAsStream("hyphenation.dtd")!);
        }

        throw new SAXException(String.Format(Locale.English, "External Entity resolving unsupported:  publicId=\"{0}\" systemId=\"{1}\"", publicId, systemId));
    }

    //
    // ContentHandler methods
    //
    /// <summary>
    /// </summary>
    /// <remarks>
    /// @seeorg.xml.sax.ContentHandler#startElement(java.lang.String, java.lang.String,
    ///     java.lang.String, org.xml.sax.Attributes)
    /// </remarks>
    public virtual void StartElement(string uri, string local, string raw, IDictionary<string, string> attrs)
    {
        if (local.Equals("hyphen-char"))
        {
            string? h = attrs.GetValueOrDefaultNullable("value");
            if (h != null && h.Length == 1)
            {
                hyphenChar = h.CharAt(0);
            }
        }
        else if (local.Equals("classes"))
        {
            currElement = ElemClasses;
        }
        else if (local.Equals("patterns"))
        {
            currElement = ElemPatterns;
        }
        else if (local.Equals("exceptions"))
        {
            currElement = ElemExceptions;
            exception = new List<object>();
        }
        else if (local.Equals("hyphen"))
        {
            if (token.Length > 0)
            {
                exception.Add(token.ToString());
            }

            exception.Add(new Hyphen(attrs.GetValueOrDefaultNullable("pre"), attrs.GetValueOrDefaultNullable("no"), attrs.GetValueOrDefaultNullable("post")));
            currElement = ElemHyphen;
        }

        token.Length = 0;
    }

    /// <summary>
    /// </summary>
    /// <remarks>
    /// @seeorg.xml.sax.ContentHandler#endElement(java.lang.String, java.lang.String,
    ///     java.lang.String)
    /// </remarks>
    public virtual void EndElement(string uri, string local, string raw)
    {
        if (token.Length > 0)
        {
            string word = token.ToString();
            switch (currElement)
            {
                case ElemClasses:
                    consumer.AddClass(word);
                    break;
                case ElemExceptions:
                    exception.Add(word);
                    exception = NormalizeException(exception);
                    consumer.AddException(GetExceptionWord(exception), new List<object>(exception));
                    break;
                case ElemPatterns:
                    consumer.AddPattern(GetPattern(word), GetInterletterValues(word));
                    break;
                case ElemHyphen:
                    // nothing to do
                    break;
            }

            if (currElement != ElemHyphen)
            {
                token.Length = 0;
            }
        }

        if (currElement == ElemHyphen)
        {
            currElement = ElemExceptions;
        }
        else
        {
            currElement = 0;
        }
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeorg.xml.sax.ContentHandler#characters(char[], int, int)</remarks>
    public virtual void Characters(char[] ch, int start, int length)
    {
        StringBuilder chars = new StringBuilder(length);
        chars.Append(ch, start, length);
        string word = ReadToken(chars);
        while (word != null)
        {
            // System.out.println("\"" + word + "\"");
            switch (currElement)
            {
                case ElemClasses:
                    consumer.AddClass(word);
                    break;
                case ElemExceptions:
                    exception.Add(word);
                    exception = NormalizeException(exception);
                    consumer.AddException(GetExceptionWord(exception), new List<object>(exception));
                    exception.Clear();
                    break;
                case ElemPatterns:
                    consumer.AddPattern(GetPattern(word), GetInterletterValues(word));
                    break;
            }

            word = ReadToken(chars);
        }
    }
}
