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

namespace Lucene.Analysis.De;
internal class GermanStemmer
{
    /// <summary>
    /// Buffer for the terms while stemming them.
    /// </summary>
    private StringBuilder sb = new StringBuilder();
    /// <summary>
    /// Amount of characters that are removed with <code>substitute()</code> while stemming.
    /// </summary>
    private int substCount = 0;
    private static readonly Locale locale = new Locale.Builder().SetLanguageTag("de-DE").Build();
    /// <summary>
    /// Stemms the given term to an unique <code>discriminator</code>.
    /// </summary>
    /// <param name = "term">The term that should be stemmed.</param>
    /// <returns>Discriminator for <code>term</code></returns>
    protected virtual string Stem(string term)
    {
        // Use lowercase for medium stemming.
        term = term.ToLowerCase(locale);
        if (!IsStemmable(term))
            return term;
        // Reset the StringBuilder.
        sb.Delete(0, sb.Length());
        sb.Insert(0, term);
        // Stemming starts here...
        Substitute(sb);
        Strip(sb);
        Optimize(sb);
        Resubstitute(sb);
        RemoveParticleDenotion(sb);
        return sb.ToString();
    }

    /// <summary>
    /// Checks if a term could be stemmed.
    /// </summary>
    /// <returns>true if, and only if, the given term consists in letters.</returns>
    private bool IsStemmable(string term)
    {
        for (int c = 0; c < term.Length(); c++)
        {
            if (!Character.IsLetter(term.CharAt(c)))
                return false;
        }

        return true;
    }

    /// <summary>
    /// suffix stripping (stemming) on the current term. The stripping is reduced to the seven "base"
    /// suffixes "e", "s", "n", "t", "em", "er" and * "nd", from which all regular suffixes are build
    /// of. The simplification causes some overstemming, and way more irregular stems, but still
    /// provides unique. discriminators in the most of those cases. The algorithm is context free,
    /// except of the length restrictions.
    /// </summary>
    private void Strip(StringBuilder buffer)
    {
        bool doMore = true;
        while (doMore && buffer.Length() > 3)
        {
            if ((buffer.Length() + substCount > 5) && buffer.Substring(buffer.Length() - 2, buffer.Length()).Equals("nd"))
            {
                buffer.Delete(buffer.Length() - 2, buffer.Length());
            }
            else if ((buffer.Length() + substCount > 4) && buffer.Substring(buffer.Length() - 2, buffer.Length()).Equals("em"))
            {
                buffer.Delete(buffer.Length() - 2, buffer.Length());
            }
            else if ((buffer.Length() + substCount > 4) && buffer.Substring(buffer.Length() - 2, buffer.Length()).Equals("er"))
            {
                buffer.Delete(buffer.Length() - 2, buffer.Length());
            }
            else if (buffer.CharAt(buffer.Length() - 1) == 'e')
            {
                buffer.DeleteCharAt(buffer.Length() - 1);
            }
            else if (buffer.CharAt(buffer.Length() - 1) == 's')
            {
                buffer.DeleteCharAt(buffer.Length() - 1);
            }
            else if (buffer.CharAt(buffer.Length() - 1) == 'n')
            {
                buffer.DeleteCharAt(buffer.Length() - 1);
            }
            else // "t" occurs only as suffix of verbs.
            if (buffer.CharAt(buffer.Length() - 1) == 't')
            {
                buffer.DeleteCharAt(buffer.Length() - 1);
            }
            else
            {
                doMore = false;
            }
        }
    }

    /// <summary>
    /// Does some optimizations on the term. This optimisations are contextual.
    /// </summary>
    private void Optimize(StringBuilder buffer)
    {
        // Additional step for female plurals of professions and inhabitants.
        if (buffer.Length() > 5 && buffer.Substring(buffer.Length() - 5, buffer.Length()).Equals("erin*"))
        {
            buffer.DeleteCharAt(buffer.Length() - 1);
            Strip(buffer);
        }

        // Additional step for irregular plural nouns like "Matrizen -> Matrix".
        // NOTE: this length constraint is probably not a great value, it's just to prevent AIOOBE on
        // empty terms
        if (buffer.Length() > 0 && buffer.CharAt(buffer.Length() - 1) == ('z'))
        {
            buffer.SetCharAt(buffer.Length() - 1, 'x');
        }
    }

    /// <summary>
    /// Removes a particle denotion ("ge") from a term.
    /// </summary>
    private void RemoveParticleDenotion(StringBuilder buffer)
    {
        if (buffer.Length() > 4)
        {
            for (int c = 0; c < buffer.Length() - 3; c++)
            {
                if (buffer.Substring(c, c + 4).Equals("gege"))
                {
                    buffer.Delete(c, c + 2);
                    return;
                }
            }
        }
    }

    /// <summary>
    /// Do some substitutions for the term to reduce overstemming:
    /// 
    /// <p>- Substitute Umlauts with their corresponding vowel:{@code äöü -> aou}, "ß" is substituted
    /// by "ss" - Substitute a second char of a pair of equal characters with an asterisk: {@code ?? ->
    /// ?*} - Substitute some common character combinations with a token: {@code sch/ch/ei/ie/ig/st ->
    /// $/§/%/&/#/!}
    /// </summary>
    private void Substitute(StringBuilder buffer)
    {
        substCount = 0;
        for (int c = 0; c < buffer.Length(); c++)
        {
            // Replace the second char of a pair of the equal characters with an asterisk
            if (c > 0 && buffer.CharAt(c) == buffer.CharAt(c - 1))
            {
                buffer.SetCharAt(c, '*');
            }
            else // Substitute Umlauts.
            if (buffer.CharAt(c) == 'ä')
            {
                buffer.SetCharAt(c, 'a');
            }
            else if (buffer.CharAt(c) == 'ö')
            {
                buffer.SetCharAt(c, 'o');
            }
            else if (buffer.CharAt(c) == 'ü')
            {
                buffer.SetCharAt(c, 'u');
            }
            else // Fix bug so that 'ß' at the end of a word is replaced.
            if (buffer.CharAt(c) == 'ß')
            {
                buffer.SetCharAt(c, 's');
                buffer.Insert(c + 1, 's');
                substCount++;
            }

            // Take care that at least one character is left left side from the current one
            if (c < buffer.Length() - 1)
            {
                // Masking several common character combinations with an token
                if ((c < buffer.Length() - 2) && buffer.CharAt(c) == 's' && buffer.CharAt(c + 1) == 'c' && buffer.CharAt(c + 2) == 'h')
                {
                    buffer.SetCharAt(c, '$');
                    buffer.Delete(c + 1, c + 3);
                    substCount += 2;
                }
                else if (buffer.CharAt(c) == 'c' && buffer.CharAt(c + 1) == 'h')
                {
                    buffer.SetCharAt(c, '§');
                    buffer.DeleteCharAt(c + 1);
                    substCount++;
                }
                else if (buffer.CharAt(c) == 'e' && buffer.CharAt(c + 1) == 'i')
                {
                    buffer.SetCharAt(c, '%');
                    buffer.DeleteCharAt(c + 1);
                    substCount++;
                }
                else if (buffer.CharAt(c) == 'i' && buffer.CharAt(c + 1) == 'e')
                {
                    buffer.SetCharAt(c, '&');
                    buffer.DeleteCharAt(c + 1);
                    substCount++;
                }
                else if (buffer.CharAt(c) == 'i' && buffer.CharAt(c + 1) == 'g')
                {
                    buffer.SetCharAt(c, '#');
                    buffer.DeleteCharAt(c + 1);
                    substCount++;
                }
                else if (buffer.CharAt(c) == 's' && buffer.CharAt(c + 1) == 't')
                {
                    buffer.SetCharAt(c, '!');
                    buffer.DeleteCharAt(c + 1);
                    substCount++;
                }
            }
        }
    }

    /// <summary>
    /// Undoes the changes made by substitute(). That are character pairs and character combinations.
    /// Umlauts will remain as their corresponding vowel, as "ß" remains as "ss".
    /// </summary>
    private void Resubstitute(StringBuilder buffer)
    {
        for (int c = 0; c < buffer.Length(); c++)
        {
            if (buffer.CharAt(c) == '*')
            {
                char x = buffer.CharAt(c - 1);
                buffer.SetCharAt(c, x);
            }
            else if (buffer.CharAt(c) == '$')
            {
                buffer.SetCharAt(c, 's');
                buffer.Insert(c + 1, new char[] { 'c', 'h' }, 0, 2);
            }
            else if (buffer.CharAt(c) == '§')
            {
                buffer.SetCharAt(c, 'c');
                buffer.Insert(c + 1, 'h');
            }
            else if (buffer.CharAt(c) == '%')
            {
                buffer.SetCharAt(c, 'e');
                buffer.Insert(c + 1, 'i');
            }
            else if (buffer.CharAt(c) == '&')
            {
                buffer.SetCharAt(c, 'i');
                buffer.Insert(c + 1, 'e');
            }
            else if (buffer.CharAt(c) == '#')
            {
                buffer.SetCharAt(c, 'i');
                buffer.Insert(c + 1, 'g');
            }
            else if (buffer.CharAt(c) == '!')
            {
                buffer.SetCharAt(c, 's');
                buffer.Insert(c + 1, 't');
            }
        }
    }
}