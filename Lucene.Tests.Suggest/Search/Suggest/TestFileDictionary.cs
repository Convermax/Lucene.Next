using System.Globalization;
using System.Text;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.Suggest;

public class TestFileDictionary : LuceneTestCase
{
    private KeyValuePair<IList<string>, string> GenerateFileEntry(string fieldDelimiter, bool hasWeight, bool hasPayload)
    {
        IList<string> entryValues = new List<string>();
        StringBuilder sb = new StringBuilder();
        string term = TestUtil.RandomSimpleString(Random(), 1, 300);
        sb.Append(term);
        entryValues.Add(term);
        if (hasWeight)
        {
            sb.Append(fieldDelimiter);
            long weight = TestUtil.NextLong(Random(), long.MinValue, long.MaxValue);
            sb.Append(weight);
            entryValues.Add(JavaText.Format(weight));
        }

        if (hasPayload)
        {
            sb.Append(fieldDelimiter);
            string payload = TestUtil.RandomSimpleString(Random(), 1, 300);
            sb.Append(payload);
            entryValues.Add(payload);
        }

        sb.Append("\n");
        return KeyValuePair.Create(entryValues, sb.ToString());
    }

    private KeyValuePair<IList<IList<string>>, string> GenerateFileInput(int count, string fieldDelimiter, bool hasWeights, bool hasPayloads)
    {
        IList<IList<string>> entries = new List<IList<string>>();
        StringBuilder sb = new StringBuilder();
        bool hasPayload = hasPayloads;
        for (int i = 0; i < count; i++)
        {
            if (hasPayloads)
            {
                hasPayload = (i == 0) ? true : Random().NextBoolean();
            }

            KeyValuePair<IList<string>, string> entrySet = GenerateFileEntry(fieldDelimiter, (!hasPayloads && hasWeights) ? Random().NextBoolean() : hasWeights, hasPayload);
            entries.Add(entrySet.Key);
            sb.Append(entrySet.Value);
        }

        return KeyValuePair.Create(entries, sb.ToString());
    }

    public virtual void TestFileWithTerm()
    {
        KeyValuePair<IList<IList<string>>, string> fileInput = GenerateFileInput(AtLeast(100), FileDictionary.DefaultFieldDelimiter, false, false);
        Stream inputReader = new MemoryStream(fileInput.Value.GetBytes(Encoding.UTF8));
        FileDictionary dictionary = new FileDictionary(inputReader);
        IList<IList<string>> entries = fileInput.Key;
        IInputIterator inputIter = dictionary.GetEntryIterator();
        AssertFalse(inputIter.HasPayloads());
        BytesRef term;
        int count = 0;
        while ((term = inputIter.Next()) != null)
        {
            AssertTrue(entries.Count > count);
            IList<string> entry = entries[count];
            AssertTrue(entry.Count >= 1); // at least a term
            AssertEquals(entry[0], term.Utf8ToString());
            AssertEquals(1, inputIter.Weight());
            AssertNull(inputIter.Payload());
            count++;
        }

        AssertEquals(count, entries.Count);
    }

    public virtual void TestFileWithWeight()
    {
        KeyValuePair<IList<IList<string>>, string> fileInput = GenerateFileInput(AtLeast(100), FileDictionary.DefaultFieldDelimiter, true, false);
        Stream inputReader = new MemoryStream(fileInput.Value.GetBytes(Encoding.UTF8));
        FileDictionary dictionary = new FileDictionary(inputReader);
        IList<IList<string>> entries = fileInput.Key;
        IInputIterator inputIter = dictionary.GetEntryIterator();
        AssertFalse(inputIter.HasPayloads());
        BytesRef term;
        int count = 0;
        while ((term = inputIter.Next()) != null)
        {
            AssertTrue(entries.Count > count);
            IList<string> entry = entries[count];
            AssertTrue(entry.Count >= 1); // at least a term
            AssertEquals(entry[0], term.Utf8ToString());
            AssertEquals((entry.Count == 2) ? long.Parse(entry[1], CultureInfo.InvariantCulture) : 1, inputIter.Weight());
            AssertNull(inputIter.Payload());
            count++;
        }

        AssertEquals(count, entries.Count);
    }

    public virtual void TestFileWithWeightAndPayload()
    {
        KeyValuePair<IList<IList<string>>, string> fileInput = GenerateFileInput(AtLeast(100), FileDictionary.DefaultFieldDelimiter, true, true);
        Stream inputReader = new MemoryStream(fileInput.Value.GetBytes(Encoding.UTF8));
        FileDictionary dictionary = new FileDictionary(inputReader);
        IList<IList<string>> entries = fileInput.Key;
        IInputIterator inputIter = dictionary.GetEntryIterator();
        AssertTrue(inputIter.HasPayloads());
        BytesRef term;
        int count = 0;
        while ((term = inputIter.Next()) != null)
        {
            AssertTrue(entries.Count > count);
            IList<string> entry = entries[count];
            AssertTrue(entry.Count >= 2); // at least term and weight
            AssertEquals(entry[0], term.Utf8ToString());
            AssertEquals(long.Parse(entry[1], CultureInfo.InvariantCulture), inputIter.Weight());
            if (entry.Count == 3)
            {
                AssertEquals(entry[2], inputIter.Payload().Utf8ToString());
            }
            else
            {
                AssertEquals(inputIter.Payload().Length, 0);
            }

            count++;
        }

        AssertEquals(count, entries.Count);
    }

    public virtual void TestFileWithOneEntry()
    {
        KeyValuePair<IList<IList<string>>, string> fileInput = GenerateFileInput(1, FileDictionary.DefaultFieldDelimiter, true, true);
        Stream inputReader = new MemoryStream(fileInput.Value.GetBytes(Encoding.UTF8));
        FileDictionary dictionary = new FileDictionary(inputReader);
        IList<IList<string>> entries = fileInput.Key;
        IInputIterator inputIter = dictionary.GetEntryIterator();
        AssertTrue(inputIter.HasPayloads());
        BytesRef term;
        int count = 0;
        while ((term = inputIter.Next()) != null)
        {
            AssertTrue(entries.Count > count);
            IList<string> entry = entries[count];
            AssertTrue(entry.Count >= 2); // at least term and weight
            AssertEquals(entry[0], term.Utf8ToString());
            AssertEquals(long.Parse(entry[1], CultureInfo.InvariantCulture), inputIter.Weight());
            if (entry.Count == 3)
            {
                AssertEquals(entry[2], inputIter.Payload().Utf8ToString());
            }
            else
            {
                AssertEquals(inputIter.Payload().Length, 0);
            }

            count++;
        }

        AssertEquals(count, entries.Count);
    }

    public virtual void TestFileWithDifferentDelimiter()
    {
        KeyValuePair<IList<IList<string>>, string> fileInput = GenerateFileInput(AtLeast(100), " , ", true, true);
        Stream inputReader = new MemoryStream(fileInput.Value.GetBytes(Encoding.UTF8));
        FileDictionary dictionary = new FileDictionary(inputReader, " , ");
        IList<IList<string>> entries = fileInput.Key;
        IInputIterator inputIter = dictionary.GetEntryIterator();
        AssertTrue(inputIter.HasPayloads());
        BytesRef term;
        int count = 0;
        while ((term = inputIter.Next()) != null)
        {
            AssertTrue(entries.Count > count);
            IList<string> entry = entries[count];
            AssertTrue(entry.Count >= 2); // at least term and weight
            AssertEquals(entry[0], term.Utf8ToString());
            AssertEquals(long.Parse(entry[1], CultureInfo.InvariantCulture), inputIter.Weight());
            if (entry.Count == 3)
            {
                AssertEquals(entry[2], inputIter.Payload().Utf8ToString());
            }
            else
            {
                AssertEquals(inputIter.Payload().Length, 0);
            }

            count++;
        }

        AssertEquals(count, entries.Count);
    }
}
