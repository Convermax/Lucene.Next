using System.Runtime.CompilerServices;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Search.UHighlight;

/// <summary>
/// Associates a label with a CharArrayMatcher to distinguish different sources for terms in
/// highlighting
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public interface ILabelledCharArrayMatcher : ICharArrayMatcher
{
    /// <returns>the label for this matcher</returns>
    string Label { get; }

    /// <summary>
    /// Associates a label with a CharArrayMatcher
    /// </summary>
    static ILabelledCharArrayMatcher Wrap(string label, ICharArrayMatcher @in)
    {
        return new AnonymousLabelledCharArrayMatcher(label, @in);
    }

    private sealed class AnonymousLabelledCharArrayMatcher(string label, ICharArrayMatcher @in) : ILabelledCharArrayMatcher
    {
        public string Label => label;

        public bool Match(char[] s, int offset, int length)
        {
            return @in.Match(s, offset, length);
        }

        // TokenStreamOffsetStrategy takes this for the term. In Java it is the name of the class and a hash, another one for each matcher
        public override string ToString() => $"{label}@{RuntimeHelpers.GetHashCode(this):x}";
    }

    /// <summary>
    /// Returns a representation of the automaton that matches char[] instead of byte[]
    /// </summary>
    static ILabelledCharArrayMatcher Wrap(string label, IByteRunnable runAutomaton)
    {
        return Wrap(label, new ByteRunnableCharArrayMatcher(runAutomaton));
    }

    private sealed class ByteRunnableCharArrayMatcher(IByteRunnable runAutomaton) : ICharArrayMatcher
    {
        public bool Match(char[] chars, int offset, int length)
        {
            int state = 0;
            int maxIdx = offset + length;
            for (int i = offset; i < maxIdx; i++)
            {
                int code = chars[i];
                int b;
                // UTF16 to UTF8   (inlined logic from UnicodeUtil.UTF16toUTF8 )
                if (code < 0x80)
                {
                    state = runAutomaton.Step(state, code);
                    if (state == -1)
                        return false;
                }
                else if (code < 0x800)
                {
                    b = (0xC0 | (code >> 6));
                    state = runAutomaton.Step(state, b);
                    if (state == -1)
                        return false;
                    b = (0x80 | (code & 0x3F));
                    state = runAutomaton.Step(state, b);
                    if (state == -1)
                        return false;
                }
                else
                {
                    // more complex
                    byte[] utf8Bytes = new byte[4 * (maxIdx - i)];
                    int utf8Len = UnicodeUtil.UTF16toUTF8(chars, i, maxIdx - i, utf8Bytes);
                    for (int utfIdx = 0; utfIdx < utf8Len; utfIdx++)
                    {
                        state = runAutomaton.Step(state, utf8Bytes[utfIdx] & 0xFF);
                        if (state == -1)
                            return false;
                    }

                    break;
                }
            }

            return runAutomaton.IsAccept(state);
        }
    }
}
