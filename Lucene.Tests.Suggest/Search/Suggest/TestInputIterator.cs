using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.Suggest;

public class TestInputIterator : LuceneTestCase
{
    public virtual void TestEmpty()
    {
        InputArrayIterator iterator = new InputArrayIterator(new Input[0]);
        using (Directory dir = GetDirectory())
        {
            IInputIterator wrapper = new SortedInputIterator(dir, "sorted", iterator);
            AssertNull(wrapper.Next());
            wrapper = new UnsortedInputIterator(iterator);
            AssertNull(wrapper.Next());
        }
    }

    public virtual void TestTerms()
    {
        Random random = NonAssertingRandom(Random());
        int num = AtLeast(5000);

        TreeMap<BytesRef, KeyValuePair<long, BytesRef>> sorted = new TreeMap<BytesRef, KeyValuePair<long, BytesRef>>();
        TreeMap<BytesRef, long> sortedWithoutPayload = new TreeMap<BytesRef, long>();
        TreeMap<BytesRef, KeyValuePair<long, HashSet<BytesRef>>> sortedWithContext = new TreeMap<BytesRef, KeyValuePair<long, HashSet<BytesRef>>>();
        TreeMap<BytesRef, KeyValuePair<long, KeyValuePair<BytesRef, HashSet<BytesRef>>>> sortedWithPayloadAndContext = new TreeMap<BytesRef, KeyValuePair<long, KeyValuePair<BytesRef, HashSet<BytesRef>>>>();
        Input[] unsorted = new Input[num];
        Input[] unsortedWithoutPayload = new Input[num];
        Input[] unsortedWithContexts = new Input[num];
        Input[] unsortedWithPayloadAndContext = new Input[num];
        HashSet<BytesRef> ctxs;
        for (int i = 0; i < num; i++)
        {
            BytesRef key = new BytesRef();
            BytesRef payload;
            ctxs = new HashSet<BytesRef>();
            do
            {
                key = new BytesRef(TestUtil.RandomUnicodeString(random));
                payload = new BytesRef(TestUtil.RandomUnicodeString(random));
                for (int j = 0; j < AtLeast(2); j++)
                {
                    ctxs.Add(new BytesRef(TestUtil.RandomUnicodeString(random)));
                }
            }
            while (sorted.ContainsKey(key));
            long value = random.NextLong();
            sortedWithoutPayload.Put(key, value);
            sorted.Put(key, KeyValuePair.Create(value, payload));
            sortedWithContext.Put(key, KeyValuePair.Create(value, ctxs));
            sortedWithPayloadAndContext.Put(key, KeyValuePair.Create(value, KeyValuePair.Create(payload, ctxs)));
            unsorted[i] = new Input(key, value, payload);
            unsortedWithoutPayload[i] = new Input(key, value);
            unsortedWithContexts[i] = new Input(key, value, ctxs);
            unsortedWithPayloadAndContext[i] = new Input(key, value, payload, ctxs);
        }

        // test the sorted iterator wrapper with payloads
        using (Directory tempDir = GetDirectory())
        {
            IInputIterator wrapperPayloads = new SortedInputIterator(tempDir, "sorted", new InputArrayIterator(unsorted));
            IEnumerator<KeyValuePair<BytesRef, KeyValuePair<long, BytesRef>>> expected = sorted.GetEntrySet().GetEnumerator();
            while (expected.MoveNext())
            {
                KeyValuePair<BytesRef, KeyValuePair<long, BytesRef>> entry = expected.Current;

                AssertEquals(entry.Key, wrapperPayloads.Next());
                AssertEquals(entry.Value.GetKey(), wrapperPayloads.Weight());
                AssertEquals(entry.Value.GetValue(), wrapperPayloads.Payload());
            }

            AssertNull(wrapperPayloads.Next());
        }

        // test the sorted iterator wrapper with contexts
        using (Directory tempDir = GetDirectory())
        {
            IInputIterator wrapperContexts = new SortedInputIterator(tempDir, "sorted", new InputArrayIterator(unsortedWithContexts));
            IEnumerator<KeyValuePair<BytesRef, KeyValuePair<long, HashSet<BytesRef>>>> actualEntries = sortedWithContext.GetEntrySet().GetEnumerator();
            while (actualEntries.MoveNext())
            {
                KeyValuePair<BytesRef, KeyValuePair<long, HashSet<BytesRef>>> entry = actualEntries.Current;
                AssertEquals(entry.Key, wrapperContexts.Next());
                AssertEquals(entry.Value.GetKey(), wrapperContexts.Weight());
                HashSet<BytesRef> actualCtxs = entry.Value.GetValue();
                AssertEquals(actualCtxs, wrapperContexts.Contexts());
            }

            AssertNull(wrapperContexts.Next());
        }

        // test the sorted iterator wrapper with contexts and payload
        using (Directory tempDir = GetDirectory())
        {
            IInputIterator wrapperBoth = new SortedInputIterator(tempDir, "sorter", new InputArrayIterator(unsortedWithPayloadAndContext));
            IEnumerator<KeyValuePair<BytesRef, KeyValuePair<long, KeyValuePair<BytesRef, HashSet<BytesRef>>>>> expectedPayloadContextEntries = sortedWithPayloadAndContext.GetEntrySet().GetEnumerator();
            while (expectedPayloadContextEntries.MoveNext())
            {
                KeyValuePair<BytesRef, KeyValuePair<long, KeyValuePair<BytesRef, HashSet<BytesRef>>>> entry = expectedPayloadContextEntries.Current;
                AssertEquals(entry.Key, wrapperBoth.Next());
                AssertEquals(entry.Value.GetKey(), wrapperBoth.Weight());
                HashSet<BytesRef> actualCtxs = entry.Value.GetValue().GetValue();
                AssertEquals(actualCtxs, wrapperBoth.Contexts());
                BytesRef actualPayload = entry.Value.GetValue().GetKey();
                AssertEquals(actualPayload, wrapperBoth.Payload());
            }

            AssertNull(wrapperBoth.Next());
        }

        // test the unsorted iterator wrapper with payloads
        IInputIterator wrapper = new UnsortedInputIterator(new InputArrayIterator(unsorted));
        TreeMap<BytesRef, KeyValuePair<long, BytesRef>> actual = new TreeMap<BytesRef, KeyValuePair<long, BytesRef>>();
        BytesRef nextKey;
        while ((nextKey = wrapper.Next()) != null)
        {
            long value = wrapper.Weight();
            BytesRef payload = wrapper.Payload();
            actual.Put(BytesRef.DeepCopyOf(nextKey), KeyValuePair.Create(value, BytesRef.DeepCopyOf(payload)));
        }

        AssertEquals(sorted, actual);

        // test the sorted iterator wrapper without payloads
        using (Directory tempDir = GetDirectory())
        {
            IInputIterator sortedNoPayload = new SortedInputIterator(tempDir, "sorted", new InputArrayIterator(unsortedWithoutPayload));
            IEnumerator<KeyValuePair<BytesRef, long>> expectedWithoutPayload = sortedWithoutPayload.GetEntrySet().GetEnumerator();
            while (expectedWithoutPayload.MoveNext())
            {
                KeyValuePair<BytesRef, long> entry = expectedWithoutPayload.Current;

                AssertEquals(entry.Key, sortedNoPayload.Next());
                AssertEquals(entry.Value, sortedNoPayload.Weight());
                AssertNull(sortedNoPayload.Payload());
            }

            AssertNull(sortedNoPayload.Next());
        }

        // test the unsorted iterator wrapper without payloads
        IInputIterator wrapperWithoutPayload = new UnsortedInputIterator(new InputArrayIterator(unsortedWithoutPayload));
        TreeMap<BytesRef, long> actualWithoutPayload = new TreeMap<BytesRef, long>();
        while ((nextKey = wrapperWithoutPayload.Next()) != null)
        {
            long value = wrapperWithoutPayload.Weight();
            AssertNull(wrapperWithoutPayload.Payload());
            actualWithoutPayload.Put(BytesRef.DeepCopyOf(nextKey), value);
        }

        AssertEquals(sortedWithoutPayload, actualWithoutPayload);
    }

    public static long AsLong(BytesRef b)
    {
        return (((long)AsIntInternal(b, b.Offset) << 32) | AsIntInternal(b, b.Offset + 4) & 0xFFFFFFFFL);
    }

    private static int AsIntInternal(BytesRef b, int pos)
    {
        return ((b.Bytes[pos++] & 0xFF) << 24) | ((b.Bytes[pos++] & 0xFF) << 16) | ((b.Bytes[pos++] & 0xFF) << 8) | (b.Bytes[pos] & 0xFF);
    }

    private Directory GetDirectory() => NewDirectory();
}
