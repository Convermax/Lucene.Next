using Lucene.Analysis;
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

namespace Lucene.Analysis.Es;
internal class SpanishPluralStemmer
{
    private static readonly CharArraySet invariants;
    private static readonly CharArraySet specialCases;
    private static readonly List<string> invariantsList = DummyArrays.AsList("abrebotellas", "abrecartas", "abrelatas", "afueras", "albatros", "albricias", "aledaños", "alexis", "alicates", "analisis", "andurriales", "antitesis", "añicos", "apendicitis", "apocalipsis", "arcoiris", "aries", "bilis", "boletus", "boris", "brindis", "cactus", "canutas", "caries", "cascanueces", "cascarrabias", "ciempies", "cifosis", "cortaplumas", "corpus", "cosmos", "cosquillas", "creces", "crisis", "cuatrocientas", "cuatrocientos", "cuelgacapas", "cuentacuentos", "cuentapasos", "cumpleaños", "doscientas", "doscientos", "dosis", "enseres", "entonces", "esponsales", "estatus", "exequias", "fauces", "forceps", "fotosintesis", "gafas", "gafotas", "gargaras", "gris", "honorarios", "ictus", "jueves", "lapsus", "lavacoches", "lavaplatos", "limpiabotas", "lunes", "maitines", "martes", "mondadientes", "novecientas", "novecientos", "nupcias", "ochocientas", "ochocientos", "pais", "paris", "parabrisas", "paracaidas", "parachoques", "paraguas", "pararrayos", "pisapapeles", "piscis", "portaaviones", "portamaletas", "portamantas", "quinientas", "quinientos", "quitamanchas", "recogepelotas", "rictus", "rompeolas", "sacacorchos", "sacapuntas", "saltamontes", "salvavidas", "seis", "seiscientas", "seiscientos", "setecientas", "setecientos", "sintesis", "tenis", "tifus", "trabalenguas", "vacaciones", "venus", "versus", "viacrucis", "virus", "viveres", "volandas");
    static SpanishPluralStemmer()
    {
        CharArraySet invariantSet = new CharArraySet(invariantsList, true);
        invariants = CharArraySet.UnmodifiableSet(invariantSet);
        if (Asserts.Enabled && !(invariants.Count() == invariantsList.Count()))
            throw new InvalidOperationException("invariants.Count==invariantsList.Count");
        List<string> specialCasesList = DummyArrays.AsList("yoes", "noes", "sies", "clubes", "faralaes", "albalaes", "itemes", "albumes", "sandwiches", "relojes", "bojes", "contrarreloj", "carcajes");
        CharArraySet specialSet = new CharArraySet(specialCasesList, true);
        specialCases = CharArraySet.UnmodifiableSet(specialSet);
    }

    internal virtual int Stem(char[] s, int len)
    {
        // plural have at least 4 letters (ases,eses,etc.)
        if (len < 4)
            return len;
        RemoveAccents(s, len);
        if (Invariant(s, len))
            return len;
        if (Special(s, len))
            return len - 2;
        switch (s[len - 1])
        {
            case 's':
                if (!IsVowel(s[len - 2]))
                {
                    // no vocals, singular words ending with consonant
                    return len - 1;
                }

                if ((s[len - 4] == 'q' || (s[len - 4] == 'g') && s[len - 3] == 'u' && (s[len - 2] == 'i' || s[len - 2] == 'e')))
                {
                    // maniquis,caquis, parques
                    return len - 1;
                }

                if (IsVowel(s[len - 4]) && (s[len - 3] == 'r') && s[len - 2] == 'e')
                {
                    // escaneres, alfileres, amores, cables
                    return len - 2;
                }

                if (IsVowel(s[len - 4]) && (s[len - 3] == 'd' || s[len - 3] == 'l' || s[len - 3] == 'n' || s[len - 3] == 'x') && s[len - 2] == 'e')
                {
                    // abades, comerciales, faxes,  relojes,
                    return len - 2;
                }

                if ((s[len - 3] == 'y' || s[len - 3] == 'u') && s[len - 2] == 'e')
                {
                    // bambues,leyes
                    return len - 2;
                }

                if ((s[len - 4] == 'u' || s[len - 4] == 'l' || s[len - 4] == 'r' || s[len - 4] == 't' || s[len - 4] == 'n') && (s[len - 3] == 'i') && s[len - 2] == 'e')
                {
                    // jabalies,israelies, maniquies
                    return len - 2;
                }

                if ((s[len - 3] == 's' && s[len - 2] == 'e'))
                {
                    // reses
                    return len - 2;
                }

                if (IsVowel(s[len - 3]) && s[len - 2] == 'i')
                {
                    // jerseis
                    s[len - 2] = 'y';
                    return len - 1;
                }

                if (s[len - 3] == 'd' && s[len - 2] == 'i')
                {
                    // brandis
                    s[len - 2] = 'y';
                    return len - 1;
                }

                if (s[len - 2] == 'e' && s[len - 3] == 'c')
                {
                    // voces-->voz
                    s[len - 3] = 'z';
                    return len - 2;
                }

                if (IsVowel(s[len - 2]))
                {
                    return len - 1;
                }

                break;
        }

        return len;
    }

    private bool IsVowel(char c)
    {
        bool res = false;
        if (c == 'a' || c == 'e' || c == 'i' || c == 'o' || c == 'u')
        {
            res = true;
        }

        return res;
    }

    private bool Invariant(char[] s, int len)
    {
        return invariants.Contains(s, 0, len);
    }

    private bool Special(char[] s, int len)
    {
        return specialCases.Contains(s, 0, len);
    }

    private void RemoveAccents(char[] s, int len)
    {
        for (int i = 0; i < len; i++)
        {
            switch (s[i])
            {
                case 'à':
                case 'á':
                case 'â':
                case 'ä':
                    s[i] = 'a';
                    break;
                case 'ò':
                case 'ó':
                case 'ô':
                case 'ö':
                    s[i] = 'o';
                    break;
                case 'è':
                case 'é':
                case 'ê':
                case 'ë':
                    s[i] = 'e';
                    break;
                case 'ù':
                case 'ú':
                case 'û':
                case 'ü':
                    s[i] = 'u';
                    break;
                case 'ì':
                case 'í':
                case 'î':
                case 'ï':
                    s[i] = 'i';
                    break;
            }
        }
    }
}
