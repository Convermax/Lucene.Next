using System.Text;
using Lucene.Search.Suggest;
using Lucene.Util;

namespace Lucene.Search.Spell;

/// <summary>
/// <para>
/// IDictionary represented by a text file.
/// </para>
/// <para>
/// Format allowed: 1 word per line:<br/>
/// word1<br/>
/// word2<br/>
/// word3<br/>
/// </para>
/// </summary>
public class PlainTextDictionary : IDictionary
{
    private TextReader @in;

    /// <summary>
    /// <para>
    /// Creates a dictionary based on a Path.
    /// </para>
    /// <para>
    /// NOTE: content is treated as UTF-8
    /// </para>
    /// </summary>
    public PlainTextDictionary(FileSystemInfo path)
    {
        @in = Files.NewBufferedReader(path, Encoding.UTF8);
    }

    /// <summary>
    /// <para>
    /// Creates a dictionary based on an inputstream.
    /// </para>
    /// <para>
    /// NOTE: content is treated as UTF-8
    /// </para>
    /// </summary>
    public PlainTextDictionary(Stream dictFile)
    {
        @in = IOUtils.GetDecodingReader(dictFile, Encoding.UTF8);
    }

    /// <summary>
    /// Creates a dictionary based on a reader.
    /// </summary>
    public PlainTextDictionary(TextReader reader)
    {
        @in = reader;
    }

    public virtual IInputIterator GetEntryIterator() => new IInputIterator.InputIteratorWrapper(new FileIterator(this));

    internal sealed class FileIterator(PlainTextDictionary pclass) : IBytesRefIterator
    {
        private bool done = false;
        private readonly BytesRefBuilder spare = new BytesRefBuilder();

        public BytesRef Next()
        {
            if (done)
            {
                return null;
            }

            BytesRef result;
            try
            {
                string line;
                if ((line = pclass.@in.ReadLine()) != null)
                {
                    spare.CopyChars(line);
                    result = spare.Get();
                }
                else
                {
                    done = true;
                    IOUtils.Dispose(pclass.@in);
                    result = null;
                }
            }
            catch (Exception t)
            {
                IOUtils.CloseWhileSuppressingExceptions(t, pclass.@in);
                throw;
            }

            return result;
        }
    }
}
