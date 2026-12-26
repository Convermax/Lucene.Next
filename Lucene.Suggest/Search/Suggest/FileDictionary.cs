using System.Globalization;
using System.Text;
using Lucene.Search.Spell;
using Lucene.Util;

namespace Lucene.Search.Suggest;

/// <summary>
/// <para>
/// IDictionary represented by a text file.
/// </para>
/// <para>
/// Format allowed: 1 entry per line:<br/>
/// An entry can be: <br/>
/// </para>
/// <list type="bullet">
/// <item><description>suggestion</description></item>
/// <item><description>suggestion <c>fieldDelimiter</c> weight</description></item>
/// <item><description>suggestion <c>fieldDelimiter</c> weight <c>fieldDelimiter</c> payload</description></item>
/// </list>
/// <para>
/// where the default <c>fieldDelimiter</c> is <see cref="DefaultFieldDelimiter"/><br/>
/// </para>
/// <para>
/// <b>NOTE:</b>
/// </para>
/// <list type="bullet">
/// <item><description>In order to have payload enabled, the first entry has to have a payload</description></item>
/// <item><description>If the weight for an entry is not specified then a value of 1 is used</description></item>
/// <item><description>A payload cannot be specified without having the weight specified for an entry</description></item>
/// <item><description>If the payload for an entry is not specified (assuming payload is enabled) then an empty
///       payload is returned</description></item>
/// <item><description>An entry cannot have more than two <c>fieldDelimiter</c></description></item>
/// </list>
/// <para>
/// <b>Example:</b><br/>
/// word1 word2 TAB 100 TAB payload1<br/>
/// word3 TAB 101<br/>
/// word4 word3 TAB 102<br/>
/// </para>
/// </summary>
public class FileDictionary : IDictionary
{
    /// <summary>
    /// Tab-delimited fields are most common thus the default, but one can override this via the
    /// constructor
    /// </summary>
    public static readonly string DefaultFieldDelimiter = "\t";

    private TextReader @in;
    private string line;
    private bool done = false;
    private readonly string fieldDelimiter;

    /// <summary>
    /// <para>
    /// Creates a dictionary based on an inputstream. Using <see cref="DefaultFieldDelimiter"/> as the
    /// field separator in a line.
    /// </para>
    /// <para>
    /// NOTE: content is treated as UTF-8
    /// </para>
    /// </summary>
    public FileDictionary(Stream dictFile) : this(dictFile, DefaultFieldDelimiter)
    {
    }

    /// <summary>
    /// Creates a dictionary based on a reader. Using <see cref="DefaultFieldDelimiter"/> as the field
    /// separator in a line.
    /// </summary>
    public FileDictionary(TextReader reader) : this(reader, DefaultFieldDelimiter)
    {
    }

    /// <summary>
    /// Creates a dictionary based on a reader. Using <c>fieldDelimiter</c> to separate out the
    /// fields in a line.
    /// </summary>
    public FileDictionary(TextReader reader, string fieldDelimiter)
    {
        @in = reader;
        this.fieldDelimiter = fieldDelimiter;
    }

    /// <summary>
    /// <para>
    /// Creates a dictionary based on an inputstream. Using <c>fieldDelimiter</c> to separate out
    /// the fields in a line.
    /// </para>
    /// <para>
    /// NOTE: content is treated as UTF-8
    /// </para>
    /// </summary>
    public FileDictionary(Stream dictFile, string fieldDelimiter)
    {
        @in = IOUtils.GetDecodingReader(dictFile, Encoding.UTF8);
        this.fieldDelimiter = fieldDelimiter;
    }

    public virtual IInputIterator GetEntryIterator()
    {
        try
        {
            return new FileIterator(this);
        }
        catch (IOException e)
        {
            throw new Exception(e.Message, e);
        }
    }

    internal sealed class FileIterator : IInputIterator
    {
        private readonly FileDictionary pclass;
        private long curWeight;
        private readonly BytesRefBuilder spare = new BytesRefBuilder();
        private BytesRefBuilder curPayload = new BytesRefBuilder();
        private bool isFirstLine = true;
        private bool hasPayloads = false;

        internal FileIterator(FileDictionary pclass)
        {
            this.pclass = pclass;
            pclass.line = pclass.@in.ReadLine();
            if (pclass.line == null)
            {
                pclass.done = true;
                IOUtils.Dispose(pclass.@in);
            }
            else
            {
                string[] fields = pclass.line.SplitRegex(pclass.fieldDelimiter);
                if (fields.Length > 3)
                {
                    throw new ArgumentException("More than 3 fields in one line");
                }
                else if (fields.Length == 3)
                { // term, weight, payload
                    hasPayloads = true;
                    spare.CopyChars(fields[0]);
                    ReadWeight(fields[1]);
                    curPayload.CopyChars(fields[2]);
                }
                else if (fields.Length == 2)
                { // term, weight
                    spare.CopyChars(fields[0]);
                    ReadWeight(fields[1]);
                }
                else
                { // only term
                    spare.CopyChars(fields[0]);
                    curWeight = 1;
                }
            }
        }

        public long Weight()
        {
            return curWeight;
        }

        public BytesRef Next()
        {
            if (pclass.done)
            {
                return null;
            }

            if (isFirstLine)
            {
                isFirstLine = false;
                return spare.Get();
            }

            pclass.line = pclass.@in.ReadLine();
            if (pclass.line != null)
            {
                string[] fields = pclass.line.SplitRegex(pclass.fieldDelimiter);
                if (fields.Length > 3)
                {
                    throw new ArgumentException("More than 3 fields in one line");
                }
                else if (fields.Length == 3)
                { // term, weight and payload
                    spare.CopyChars(fields[0]);
                    ReadWeight(fields[1]);
                    if (hasPayloads)
                    {
                        curPayload.CopyChars(fields[2]);
                    }
                }
                else if (fields.Length == 2)
                { // term, weight
                    spare.CopyChars(fields[0]);
                    ReadWeight(fields[1]);
                    if (hasPayloads)
                    { // have an empty payload
                        curPayload = new BytesRefBuilder();
                    }
                }
                else
                { // only term
                    spare.CopyChars(fields[0]);
                    curWeight = 1;
                    if (hasPayloads)
                    {
                        curPayload = new BytesRefBuilder();
                    }
                }

                return spare.Get();
            }
            else
            {
                pclass.done = true;
                IOUtils.Dispose(pclass.@in);
                return null;
            }
        }

        public BytesRef Payload()
        {
            return (hasPayloads) ? curPayload.Get() : null;
        }

        public bool HasPayloads()
        {
            return hasPayloads;
        }

        private void ReadWeight(string weight)
        {
            // keep reading floats for bw compat
            try
            {
                curWeight = long.Parse(weight, CultureInfo.InvariantCulture);
            }
            catch (Exception e) when (e is FormatException or OverflowException)
            {
                curWeight = (long)double.Parse(weight, NumberStyles.Float, CultureInfo.InvariantCulture);
            }
        }

        public HashSet<BytesRef> Contexts()
        {
            return null;
        }

        public bool HasContexts()
        {
            return false;
        }
    }
}
