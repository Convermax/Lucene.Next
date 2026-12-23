using Lucene.Internal.Hppc;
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

namespace Lucene.Analysis.Hunspell;
public class SuggestibleEntryCache
{
    private static readonly short LOWER_CASE = (short)(WordCase.LOWER.Ordinal());
    private static readonly short NEUTRAL_CASE = (short)(WordCase.NEUTRAL.Ordinal());
    private static readonly short TITLE_CASE = (short)(WordCase.TITLE.Ordinal());
    private readonly Section[] sections;
    private SuggestibleEntryCache(IntObjectHashMap<SectionBuilder> builders, int maxLength)
    {
        sections = new Section[maxLength + 1];
        for (int i = 0; i < sections.Length; i++)
        {
            SectionBuilder builder = builders[i];
            sections[i] = builder == null ? null : builder.Build(i);
        }
    }

    internal static SuggestibleEntryCache BuildCache(WordStorage storage, Runnable checkCanceled)
    {
        var consumer = new AnonymousAction(checkCanceled);
        storage.ProcessSuggestibleWords(1, int.MaxValue, consumer.Accept);
        return new SuggestibleEntryCache(consumer.builders, consumer.maxLength);
    }

    private sealed class AnonymousAction /*: Action<FlyweightEntry>*/
    {
        internal readonly IntObjectHashMap<SectionBuilder> builders = new IntObjectHashMap<SectionBuilder>();
        internal int maxLength;
        private readonly Runnable checkCanceled;
        public AnonymousAction(Runnable checkCanceled)
        {
            this.checkCanceled = checkCanceled;
        }

        public void Accept(FlyweightEntry entry)
        {
            checkCanceled();
            CharsRef root = entry.Root();
            if (root.length > short.MaxValue)
            {
                throw new NotSupportedException("Too long dictionary entry, please report this to dev@lucene.apache.org");
            }
            else if (root.length > maxLength)
            {
                maxLength = root.length;
            }

            SectionBuilder builder;
            int index = builders.IndexOf(root.length);
            if (index < 0)
            {
                builder = new SectionBuilder();
                builders.IndexInsert(index, root.length, builder);
            }
            else
            {
                builder = builders.IndexGet(index);
            }

            builder.Add(entry);
        }
    }

    private class SectionBuilder
    {
        internal readonly StringBuilder roots = new StringBuilder(), lowRoots = new StringBuilder();
        internal short[] meta = new short[10];
        internal int[] formData = new int[10];
        internal int metaOffset, formDataOffset;
        internal virtual void Add(FlyweightEntry entry)
        {
            CharsRef root = entry.Root();
            if (root.length > short.MaxValue)
            {
                throw new NotSupportedException("Too long dictionary entry, please report this to dev@lucene.apache.org");
            }

            IntsRef forms = entry.Forms();
            short rootCase = (short)(WordCaseUtils.CaseOf(root).Ordinal());
            meta = ArrayUtil.Grow(meta, metaOffset + 2);
            meta[metaOffset] = (short)(forms.length);
            meta[metaOffset + 1] = rootCase;
            metaOffset += 2;
            ICharSequence lower = entry.LowerCaseRoot();
            for (int i = 0, len = lower.Length; i < len; i++)
            {
                lowRoots.Append(lower.CharAt(i));
            }
            if (HasUpperCase(rootCase))
            {
                roots.Append(root.chars, root.offset, root.length);
            }

            formData = ArrayUtil.Grow(formData, formDataOffset + forms.length);
            Array.Copy(forms.ints, forms.offset, formData, formDataOffset, forms.length);
            formDataOffset += forms.length;
        }

        internal virtual Section Build(int rootLength)
        {
            return new Section(rootLength, ArrayUtil.CopyOfSubArray(meta, 0, metaOffset), roots.ToString().ToCharArray(), lowRoots.ToString().ToCharArray(), ArrayUtil.CopyOfSubArray(formData, 0, formDataOffset));
        }
    }

    private static bool HasUpperCase(short rootCase)
    {
        return rootCase != LOWER_CASE && rootCase != NEUTRAL_CASE;
    }

    /// <summary>
    /// Calls the processor for every cached dictionary entry with length between <c>minLength</c> and
    /// <c>maxLength</c>, both ends inclusive. The callback entry is reused and may not be saved for
    /// later.
    /// </summary>
    public virtual void ProcessSuggestibleWords(int minLength, int maxLength, Action<FlyweightEntry> processor)
    {
        maxLength = Math.Min(maxLength, sections.Length - 1);
        for (int i = Math.Min(minLength, sections.Length); i <= maxLength; i++)
        {
            Section section = sections[i];
            if (section != null)
            {
                section.ProcessWords(processor);
            }
        }
    }

    /// <summary>
    /// </summary>
    /// <param name = "meta">The lengths of the entry sub-arrays in formData plus the case information</param>
    /// <param name = "roots">original roots if they're not all-lowercase</param>
    private record Section(int rootLength, short[] meta, char[] roots, char[] lowRoots, int[] formData)
    {
        internal virtual void ProcessWords(Action<FlyweightEntry> processor)
        {
            CharsRef chars = new CharsRef(roots, 0, Math.Min(rootLength, roots.Length));
            CharsRef lowerChars = new CharsRef(lowRoots, 0, rootLength);
            IntsRef forms = new IntsRef(formData, 0, 0);
            var entry = new AnonymousFlyweightEntry(chars, lowerChars, forms);
            for (int i = 0; i < meta.Length; i += 2)
            {
                short formDataLength = meta[i];
                short wordCase = meta[i + 1];
                forms.length = formDataLength;
                entry.wordCase = wordCase;
                processor.Accept(entry);
                lowerChars.offset += rootLength;
                if (HasUpperCase(wordCase))
                {
                    chars.offset += rootLength;
                }

                forms.offset += formDataLength;
            }
        }

        private sealed class AnonymousFlyweightEntry : FlyweightEntry
        {
            internal short wordCase;
            public override CharsRef Root()
            {
                return HasUpperCase(wordCase) ? chars : lowerChars;
            }

            public override bool HasTitleCase()
            {
                return wordCase == TITLE_CASE;
            }

            public override ICharSequence LowerCaseRoot()
            {
                return lowerChars;
            }

            public override IntsRef Forms()
            {
                return forms;
            }

            private readonly CharsRef chars;
            private readonly CharsRef lowerChars;
            private readonly IntsRef forms;
            public AnonymousFlyweightEntry(CharsRef chars, CharsRef lowerChars, IntsRef forms)
            {
                this.chars = chars;
                this.lowerChars = lowerChars;
                this.forms = forms;
            }
        }
    }
}