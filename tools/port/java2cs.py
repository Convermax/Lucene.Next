"""Translates a piece of Java into C# in the style of this code. A help for typing, not a converter: read the result against the
Java and docs/java-to-csharp.md, the compiler finds the rest. It knows the types of a snippet only from its declarations.

usage: python tools/port/java2cs.py <file.java | ->                        whole text
       python tools/port/java2cs.py <lucene checkout> <commit> <path>      the lines the commit adds to that file
or     from java2cs import translate, added
"""
import re
import subprocess
import sys

TOKEN = re.compile(r'''(?P<ws>[ \t\r\f]+)|(?P<nl>\n)|(?P<doc>/\*\*.*?\*/)|(?P<block>/\*.*?\*/)|(?P<line>//[^\n]*)
|(?P<text>"""\s*\n.*?""")|(?P<str>"(?:\\.|[^"\\])*")|(?P<chr>'(?:\\.|[^'\\])+')
|(?P<num>0[xX][0-9a-fA-F_]+[lL]?|0[bB][01_]+[lL]?|(?:\d[\d_]*\.?[\d_]*|\.\d[\d_]*)(?:[eE][+-]?\d+)?[fFdDlL]?)
|(?P<id>[A-Za-z_$][\w$]*)|(?P<op>>>>=|<<=|>>=|>>>|\.\.\.|->|::|\+\+|--|&&|\|\||[-+*/%&|^!=<>]=|<<|>>|[-+*/%&|^!~=<>?:;,.(){}\[\]@])''', re.X | re.S)

TYPES = {'NoSuchFileException': 'FileNotFoundException', 'FileOpenHint': 'object', 'UncheckedIOException': 'System.IO.IOException', 'LongUnaryOperator': 'Func<long, long>', 'IntUnaryOperator': 'Func<int, int>', 'IntSupplier': 'Func<int>', 'BooleanSupplier': 'Func<bool>', 'ShortBuffer': 'Int16Buffer', 'IntBuffer': 'Int32Buffer', 'LongBuffer': 'Int64Buffer', 'FloatBuffer': 'SingleBuffer', 'boolean': 'bool', 'String': 'string', 'Object': 'object', 'byte': 'byte', 'Integer': 'int', 'Long': 'long', 'Float': 'float', 'Double': 'double', 'Boolean': 'bool', 'Byte': 'byte', 'Short': 'short', 'Character': 'char',
         'List': 'IList', 'ArrayList': 'List', 'ConcurrentHashMap': 'ConcurrentDictionary', 'ConcurrentMap': 'ConcurrentDictionary', 'Map': 'Dictionary', 'HashMap': 'Dictionary', 'Set': 'HashSet', 'Collection': 'ICollection', 'Iterator': 'IEnumerator', 'Iterable': 'IEnumerable', 'Comparator': 'IComparer', 'Supplier': 'Func', 'Function': 'Func', 'BiFunction': 'Func', 'Consumer': 'Action', 'BiConsumer': 'Action', 'Predicate': 'Predicate',
         'CharSequence': 'ICharSequence', 'AtomicInteger': 'AtomicInt32', 'Void': 'DummyVoid', 'ClassCastException': 'InvalidCastException', 'ArrayStoreException': 'ArrayTypeMismatchException', 'ByteArrayOutputStream': 'MemoryStream', 'AtomicLong': 'AtomicInt64', 'Thread': 'ThreadWrapper', 'InputStream': 'Stream', 'OutputStream': 'Stream', 'Reader': 'System.IO.TextReader', 'StringReader': 'System.IO.StringReader', 'Closeable': 'IDisposable',
         'Throwable': 'Exception', 'InterruptedException': 'System.Threading.ThreadInterruptedException', 'ThreadInterruptedException': 'Lucene.Util.ThreadInterruptedException', 'RuntimeException': 'Exception', 'Error': 'Exception', 'IllegalArgumentException': 'ArgumentException', 'IllegalStateException': 'InvalidOperationException', 'UnsupportedOperationException': 'NotSupportedException', 'IOException': 'System.IO.IOException',
         'IndexOutOfBoundsException': 'IndexOutOfRangeException', 'ArrayIndexOutOfBoundsException': 'IndexOutOfRangeException', 'NullPointerException': 'NullReferenceException', 'EOFException': 'EndOfStreamException', 'AlreadyClosedException': 'ObjectDisposedException', 'ArithmeticException': 'OverflowException', 'NumberFormatException': 'FormatException',
         'Directory': 'Lucene.Store.Directory', 'Document': 'Lucene.Document.Document', 'IndexWriter': 'Lucene.Index.IndexWriter', 'IndexWriterConfig': 'Lucene.Index.IndexWriterConfig', 'IndexOutput': 'Lucene.Store.IndexOutput', 'Automaton': 'Lucene.Util.Automaton.Automaton', 'SegmentInfo': 'Lucene.Index.SegmentInfo'}
TYPES.update({n + '?': TYPES[n] + '?' for n in ('Integer', 'Long', 'Float', 'Double', 'Boolean')})
NUMBER = {'Integer': 'int', 'Long': 'long', 'Float': 'float', 'Double': 'double', 'Short': 'short', 'Byte': 'sbyte', 'Character': 'char'}
CONSTANT = {'MAX_VALUE': 'MaxValue', 'MIN_VALUE': 'MinValue', 'POSITIVE_INFINITY': 'PositiveInfinity', 'NEGATIVE_INFINITY': 'NegativeInfinity', 'NaN': 'NaN'}
STATIC = {'List.copyOf': 'ListUtils.CopyOf', 'Column.Density': 'Column.DensityEnum', 'Density.DENSE': 'Column.DensityEnum.DENSE', 'Density.SPARSE': 'Column.DensityEnum.SPARSE', 'IOContext.FileOpenHint': 'object', 'Float.floatToIntBits': 'FloatUtils.FloatToIntBits', 'Float.intBitsToFloat': 'FloatUtils.IntBitsToFloat', 'Float.floatToRawIntBits': 'FloatUtils.FloatToRawIntBits', 'Double.doubleToLongBits': 'BitConverter.DoubleToInt64Bits', 'Double.longBitsToDouble': 'BitConverter.Int64BitsToDouble', 'Long.valueOf': '(object)', 'VectorScorer.Bulk': 'VectorScorer.BulkClass', 'Bulk.fromRandomScorerDense': 'VectorScorer.BulkClass.FromRandomScorerDense', 'Bulk.fromRandomScorerSparse': 'VectorScorer.BulkClass.FromRandomScorerSparse', 'Long.SIZE': '(sizeof(long) * 8)', 'Integer.SIZE': '(sizeof(int) * 8)', 'Long.compareUnsigned': 'LongUtils.CompareUnsigned', 'Character.MAX_RADIX': 'Character.MaxRadix', 'Store.NO': 'Field.Store.NO', 'Store.YES': 'Field.Store.YES', 'java.util.Arrays.toString': 'DummyArrays.ToString', 'ByteOrder.LITTLE_ENDIAN': 'ByteOrder.LittleEndian', 'ByteOrder.BIG_ENDIAN': 'ByteOrder.BigEndian', 'Float.float16ToFloat': 'FloatUtils.Float16ToFloat', 'Float.floatToFloat16': 'FloatUtils.FloatToFloat16', 'Integer.compare': 'J2N.Numerics.Int32.Compare', 'Long.compare': 'J2N.Numerics.Int64.Compare', 'Float.compare': 'FloatUtils.Compare', 'Double.compare': 'DoubleUtils.Compare', 'Integer.parseInt': 'int.Parse', 'Long.parseLong': 'long.Parse', 'Short.parseShort': 'short.Parse',
          'Integer.toString': 'Convert.ToString', 'Long.toString': 'Convert.ToString', 'String.valueOf': 'Convert.ToString', 'Float.isNaN': 'float.IsNaN', 'Double.isNaN': 'double.IsNaN', 'Float.isFinite': 'float.IsFinite', 'Double.isFinite': 'double.IsFinite',
          'Math.nextUp': 'MathUtils.NextUp', 'Math.nextDown': 'MathUtils.NextDown', 'Math.round': 'MathUtils.Round', 'Math.toIntExact': 'MathUtils.ToIntExact', 'Math.ceilDiv': 'MathUtils.CeilDiv', 'Math.floorDiv': 'MathUtils.FloorDiv', 'Math.floorMod': 'MathUtils.FloorMod', 'Math.abs': 'Math.Abs', 'Math.ceil': 'Math.Ceiling', 'Math.floorMod': 'MathUtils.FloorMod',
          'Character.toLowerCase': 'CharUtils.ToLower', 'Character.toUpperCase': 'CharUtils.ToUpper', 'System.nanoTime': 'DummySystem.NanoTime', 'System.currentTimeMillis': 'DummySystem.CurrentTimeMillis', 'System.arraycopy': 'Array.Copy', 'List.of': 'ListUtils.Of', 'Arrays.asList': 'DummyArrays.AsList', 'Arrays.equals': 'DummyArrays.Equals', 'Arrays.toString': 'DummyArrays.ToString', 'Arrays.fill': 'DummyArrays.Fill', 'Arrays.sort': 'DummyArrays.Sort', 'Arrays.copyOf': 'DummyArrays.CopyOf', 'Arrays.copyOfRange': 'DummyArrays.CopyOfRange', 'Arrays.stream': 'DummyArrays.Stream', 'Arrays.hashCode': 'DummyArrays.GetHashCode', 'Thread.sleep': 'Thread.Sleep', 'Thread.currentThread': 'Thread.CurrentThread'}
METHOD = {'asShortBuffer': 'AsInt16Buffer', 'asIntBuffer': 'AsInt32Buffer', 'asLongBuffer': 'AsInt64Buffer', 'asFloatBuffer': 'AsSingleBuffer', 'close': 'Dispose', 'iterator': 'GetEnumerator', 'hashCode': 'GetHashCode', 'getClass': 'GetType', 'toArray': 'ToArray'}
plain = set()  # names of ours with a twin that has type arguments: X for Java's X<?>; apply-java.py fills it too
interfaces = set()  # names of C# interfaces, whose methods are not overridden; apply-java.py fills it
existing = set()  # names of the interfaces that ours has already; apply-java.py fills it
KEYWORDS = set('in out ref is as object string params delegate operator event lock base fixed checked unchecked decimal using namespace internal virtual override readonly struct uint ulong ushort sbyte typeof sizeof stackalloc explicit implicit extern goto foreach unsafe'.split())
JAVA = set('if for while switch catch return new throw else do try synchronized case instanceof assert super this'.split())
MODIFIERS = set('public protected private static final abstract native transient volatile synchronized default sealed'.split())
taken = set()
MAPS = {'Map', 'HashMap', 'LinkedHashMap', 'TreeMap', 'SortedMap', 'NavigableMap', 'ConcurrentHashMap', 'ConcurrentMap'}
COLLECTIONS = {'List', 'ArrayList', 'Set', 'HashSet', 'Collection', 'LinkedHashSet', 'TreeSet', 'Deque', 'Queue'} | MAPS
DELEGATES = {'QueryTimeout': 'shouldExit', 'DocMap': 'get', 'LongUnaryOperator': 'applyAsLong', 'IntUnaryOperator': 'applyAsInt', 'IntSupplier': 'getAsInt', 'BooleanSupplier': 'getAsBoolean', 'ByteArrayComparator': 'compare', 'ByteArrayPredicate': 'test', 'FloatToFloatFunction': 'apply', 'Runnable': 'run', 'IORunnable': 'run', 'Supplier': 'get', 'IOSupplier': 'get', 'Callable': 'call', 'Function': 'apply', 'IOFunction': 'apply', 'BiFunction': 'apply', 'UnaryOperator': 'apply', 'IntFunction': 'apply', 'LongFunction': 'apply', 'IntToIntFunction': 'apply',
             'Consumer': 'accept', 'BiConsumer': 'accept', 'IOConsumer': 'accept', 'IOIntConsumer': 'accept', 'LongConsumer': 'accept', 'Predicate': 'test', 'BiPredicate': 'test', 'IntPredicate': 'test', 'LongPredicate': 'test', 'LongSupplier': 'getAsLong',
             'ToIntFunction': 'applyAsInt', 'ToLongFunction': 'applyAsLong', 'ToDoubleFunction': 'applyAsDouble', 'IntToLongFunction': 'applyAsLong', 'DoubleToLongFunction': 'applyAsLong'}
REFS = {'BytesRef', 'CharsRef', 'IntsRef', 'LongsRef'}
PRIMITIVES = {'int', 'long', 'float', 'double', 'byte', 'short', 'char', 'boolean'}


class T:
    def __init__(self, kind, text, first=False, blank=False):
        self.kind, self.text, self.first, self.blank, self.mark = kind, text, first, blank, None

    def __repr__(self): return self.text


def scan(java):
    java = re.sub(r'\bnon-sealed\s+', '', java)
    out, first, blank, newlines, i = [], True, False, 1, 0
    while i < len(java):
        m = TOKEN.match(java, i)
        if not m: raise ValueError('cannot read: ' + java[i:i + 40])
        i, kind = m.end(), m.lastgroup
        if kind == 'nl': newlines += 1
        elif kind != 'ws':
            out.append(T(kind, m.group(), newlines > 0, newlines > 1))
            newlines = 0
    return out


def close(t, i, a='(', b=')'):
    """the index of the bracket that closes the one at i"""
    depth = 0
    for k in range(i, len(t)):
        if t[k].kind == 'op':
            if t[k].text == a: depth += 1
            elif t[k].text == b:
                depth -= 1
                if depth == 0: return k
    raise ValueError(f'{a} is never closed: ' + ' '.join(map(str, t[i:i + 12])))


def generics(t):
    """marks the angle brackets of type arguments, and splits >> and >>> where they close some"""
    i = 0
    while i < len(t):
        if t[i].text == '<' and (i == 0 or t[i - 1].kind == 'id' and t[i - 1].text[0].isupper() or t[i - 1].text in ('.', '{', '}', ';') or t[i - 1].text in MODIFIERS or t[i - 1].kind in ('doc', 'line', 'block')):
            depth, k = 0, i
            while k < len(t):
                x = t[k]
                if x.text == '<': depth += 1
                elif x.kind == 'op' and set(x.text) == {'>'}:
                    if len(x.text) > 1:
                        t[k:k + 1] = [T('op', '>', x.first) for _ in x.text]
                    depth -= 1
                    if depth == 0: break
                elif not (x.kind == 'id' or x.text in ('?', ',', '.', '[', ']', '&')): break
                k += 1
            if depth == 0:
                for x in t[i:k + 1]:
                    if x.text in '<>': x.mark = 'gen'
                    elif x.text == '?': x.mark = 'wild'
        i += 1


def diamonds(t):
    """new ArrayList<>() takes the type arguments of the variable it is assigned to"""
    known, i, places, wanted = {}, 0, [], {}
    while i < len(t) - 1:
        if t[i].kind == 'id' and t[i + 1].mark == 'gen' and t[i + 1].text == '<':
            k = close(t, i + 1, '<', '>')
            if k > i + 2 and k + 2 < len(t) and t[k + 1].kind == 'id' and t[k + 2].text in ('=', ';', ',', ')'): known[t[k + 1].text] = t[i + 2:k]
            if k == i + 2 and i > 2 and t[i - 1].text == 'new' and t[i - 2].text == '=' and t[i - 3].text in known: t[k:k] = [T(x.kind, x.text) for x in known[t[i - 3].text]]; mark(t, i + 1)
            elif k == i + 2 and i > 6 and ' '.join(x.text for x in t[i - 6:i:1] if x.text not in ('=',)).startswith('Collections . ') and [t[i - 2].text, t[i - 6].text] == ['(', '='] and t[i - 7].text in known: t[k:k] = [T(x.kind, x.text) for x in known[t[i - 7].text]]; mark(t, i + 1)  # Collections.synchronizedList(new ArrayList<>())
        i += 1
    # return new X<>(..) takes them from the X<..> the method returns
    for i in range(len(t) - 5, 1, -1):
        if t[i].text == 'new' and t[i - 1].text == 'return' and t[i + 2].text == '<' and t[i + 3].text == '>':
            for j in range(i - 2, -1, -1):
                if t[j].text == t[i + 1].text and t[j + 1].text == '<' and t[j + 1].mark == 'gen' and t[j + 2].text != '>':
                    k = close(t, j + 1, '<', '>')
                    if t[k + 1].kind == 'id' and t[k + 2].text == '(': t[i + 3:i + 3] = [T(x.kind, x.text) for x in t[j + 2:k]]; mark(t, i + 2); break
    # new ArrayList<>(other) that is not assigned takes them from the other
    scope = Scope(t, {})
    for i in range(len(t) - 6, 0, -1):
        if t[i].text == 'new' and t[i + 2].text == '<' and t[i + 3].text == '>' and t[i + 4].text == '(' and t[i + 5].kind == 'id' and t[i + 6].text == ')': places.append(i)
    for i in sorted(places):
        kind = scope.step(i + 4).get(t[i + 5].text, ('', False, ''))[2]
        if '<' in kind and kind.endswith('>'): wanted[i] = scan(kind[kind.index('<') + 1:-1])
    for i in sorted(wanted, reverse=True): t[i + 3:i + 3] = [T(x.kind, x.text) for x in wanted[i]]; mark(t, i + 2)


def mark(t, i):
    for x in t[i:close(t, i, '<', '>') + 1]:
        if x.text in ('<', '>'): x.mark = 'gen'
        elif x.text == '?': x.mark = 'wild'


def bounds(t):
    """class X<T extends Y> and <T extends Y> T f(): the type parameters follow the name, their bounds go into where clauses"""
    def split(i, k):
        names, clauses, part = [], [], []
        for x in t[i + 1:k] + [T('op', ',')]:
            if x.text == ',' and sum((y.text == '<') - (y.text == '>') for y in part) == 0:
                names += ([T('op', ',')] if names else []) + [part[0]]
                if len(part) > 2: clauses += [T('id', 'where'), T('id', part[0].text), T('op', ':')] + [T('op', ',') if y.text == '&' else y for y in part[2:]]
                part = []
            else: part.append(x)
        return [t[i]] + names + [t[k]], clauses
    i = 0
    while i < len(t) - 2:
        header = t[i].text in ('class', 'interface', 'record') and t[i + 1].kind == 'id' and t[i + 2].text == '<' and (i == 0 or t[i - 1].text != '.')
        method = t[i].text == '<' and t[i].mark == 'gen' and (i == 0 or t[i - 1].text in MODIFIERS or t[i - 1].text in ('{', '}', ';') or t[i - 1].kind in ('doc', 'line', 'block') or i > 1 and t[i - 2].text == '@') and t[i - 1].text != 'new'
        if header or method:
            a = i + 2 if header else i
            for x in t[a:]:
                if x.text in ('<', '>'): x.mark = 'gen'
                if x.text not in ('<', '>', ',', '.', '&', '?', '[', ']') and x.kind != 'id': break
            k = close(t, a, '<', '>'); names, clauses = split(a, k)
            if header:
                t[a:k + 1] = names; e = a + len(names)
                while e < len(t) and t[e].text not in ('{', ';'): e += close(t, e) - e + 1 if t[e].text == '(' else 1
            else:
                first = t[a].first; del t[a:k + 1]
                if first: t[a].first = True
                e = a
                while t[e].text != '(': e += 1
                t[e:e] = names; e = close(t, e + len(names)) + 1
            t[e:e] = clauses
        i += 1


def locks(t):
    """a synchronized method becomes a method with a synchronized block"""
    i = 0
    while i < len(t) - 1:
        if t[i].text == 'synchronized' and t[i + 1].text != '(':
            e = i
            while t[e].text not in ('{', ';'): e += 1
            if t[e].text == '{':
                z = close(t, e, '{', '}'); static = any(x.text == 'static' for x in t[max(0, i - 3):e] if x.kind == 'id' and x.text in MODIFIERS)
                owner = next((t[k + 1].text for k in range(i, -1, -1) if t[k].text in ('class', 'enum', 'record') and t[k + 1].kind == 'id' and (k == 0 or t[k - 1].text != '.')), 'TODO')
                t[z:z] = [T('op', '}')]
                t[e + 1:e + 1] = [T('id', 'synchronized', True), T('op', '(')] + ([T('id', owner), T('op', '.'), T('id', 'class')] if static else [T('id', 'this')]) + [T('op', ')'), T('op', '{')]
                if e + 7 < len(t): t[e + (8 if static else 6)].first = True
            if t[i].first: t[i + 1].first, t[i + 1].blank = True, t[i].blank
            del t[i]
        i += 1


def switches(t):
    """switch with arrows: as an expression it becomes C#'s own, as a statement each case gets its break"""
    i = 0
    while i < len(t):
        if t[i].kind == 'id' and t[i].text == 'switch' and t[i + 1].text == '(':
            a = close(t, i + 1) + 1; z = close(t, a, '{', '}')
            value = i > 0 and t[i - 1].text in ('return', '=', '(', ',', '->', '?', ':', '+')
            arms, k = [], a + 1
            while k < z:
                e, depth = k, 0
                while e < z and not (depth == 0 and t[e].text in ('->', ':')): depth += (t[e].text in ('(', '[')) - (t[e].text in (')', ']')); e += 1
                if e == z or t[e].text == ':': arms = None; break
                f, depth = e + 1, 0
                if t[f].text == '{': f = close(t, f, '{', '}')
                else:
                    while depth or t[f].text != ';': depth += (t[f].text in ('(', '[', '{')) - (t[f].text in (')', ']', '}')); f += 1
                arms.append((t[k:e], t[e + 1:f + 1])); k = f + 1
            if arms and value and any(b[0].text == '{' for _, b in arms) and t[i - 1].text == 'return' and t[z + 1].text == ';':
                # return switch (x) { case A -> { ..; yield y; } }: a statement whose cases return
                for n, (label, body) in enumerate(arms):
                    if body[0].text != '{': arms[n] = (label, body if body[0].text == 'throw' else [T('id', 'return')] + body)
                    else:
                        for x in body:
                            if x.text == 'yield' and x.kind == 'id': x.text = 'return'
                if not any(label[0].text == 'default' for label, _ in arms): arms.append(([T('id', 'default')], [T(x.kind, x.text) for x in scan('throw new IllegalStateException();')]))
                del t[z + 1]; t[i].first, t[i].blank = t[i - 1].first, t[i - 1].blank; del t[i - 1]; i -= 1; a -= 1; z -= 1; value = False
            if arms and not (value and any(b[0].text == '{' for _, b in arms)):
                new = []
                for label, body in arms:
                    notes = [x for x in label if x.kind in ('line', 'block')]; label = [x for x in label if x not in notes]
                    names = [x for x in label[1:]] if label[0].text == 'case' else []
                    if value:
                        new += notes + (names and [T('id', 'or') if x.text == ',' else x for x in names] or [T('id', '_')]) + [T('op', '->')] + body[:-1] + [T('op', ',')]
                    else:
                        new += notes + [T('id', label[0].text, True)]
                        for x in names: new += [T('op', ':'), T('id', 'case')] if x.text == ',' else [x]
                        new += [T('op', ':')] + body + ([] if body[0].text in ('return', 'throw') or body[0].text == '{' and any(x.text in ('return', 'throw') for x in body[-6:]) else [T('id', 'break'), T('op', ';')])
                if value:
                    first, blank = t[i].first, t[i].blank
                    if all(x.kind == 'id' or x.text in '.()' for x in t[i + 2:a - 1]): del t[a - 1], t[i + 1]; a -= 2; z -= 2
                    brace = T('op', '{'); brace.mark = 'arms'
                    t[i:z + 1] = t[i + 1:a] + [T('id', 'switch'), brace] + new[:-1] + [T('op', '}')]
                    t[i].first, t[i].blank = first, blank
                else: t[a + 1:z] = new
        i += 1


def declared(t):
    """the names a snippet declares, with their types: the first of a name counts"""
    types = {}
    for k, kind in declarations(t).items(): types.setdefault(t[k].text, kind)
    return {**types, **{name + '(': kind for name, kind in methods(t).items()}}


class Scope:
    """the names in sight while the tokens go by: each step() takes the next one"""
    def __init__(self, t, types):
        self.t, self.at, self.types, self.saved, self.depth, self.next = t, declarations(t), dict(types), [], 0, 0
        self.before = self.types  # without the parameters of the member that is being read
        self.given = False  # an = in the statement so far: a brace in it does not end what it declares

    def step(self, i):
        while self.next <= i:
            x, k = self.t[self.next], self.next; self.next += 1
            if k in self.at: self.types = {**self.types, x.text: self.at[k]}
            if x.kind != 'op': continue
            if x.text == '(': self.depth += 1
            elif x.text == ')': self.depth -= 1
            elif x.text == '{':
                inner = self.given or self.depth > 0  # an array, a lambda or an anonymous class
                self.saved.append((self.types if inner else self.before, self.depth, self.before if inner else None, self.given)); self.before, self.depth, self.given = self.types, 0, False
            elif x.text == '}' and self.saved: self.types, self.depth, before, self.given = self.saved.pop(); self.before = self.types if before is None else before
            elif x.text == '=' and self.depth == 0: self.given = True
            elif x.text == ';' and self.depth == 0: self.before, self.given = self.types, False
        return self.types


def methods(t):
    """the methods a text declares, by their C# names, with the types they return; one with two types counts as unknown"""
    found = {}
    for i in range(1, len(t) - 1):
        if t[i].kind == 'id' and t[i + 1].text == '(' and t[i].text not in JAVA and (t[i - 1].kind == 'id' and t[i - 1].text not in JAVA and t[i - 1].text not in MODIFIERS or t[i - 1].mark == 'gen' and t[i - 1].text == '>' or t[i - 1].text == ']'):
            k, array, depth = i - 1, False, 0
            while k > 0 and t[k].text in (']', '['): k, array = k - 1, True
            while k > 0 and (depth or t[k].text == '>'): depth += (t[k].text == '>') - (t[k].text == '<'); k -= 1
            if t[k].kind == 'id' and t[k].text != 'new' and (k == 0 or t[k - 1].text != 'new'):
                name, kind = t[i].text[0].upper() + t[i].text[1:], (t[k].text, array, ''.join(x.text for x in t[k:i]))
                found[name] = kind if found.get(name, kind)[:2] == kind[:2] else ('call', False, '')
    return found


def declarations(t):
    """the place of each name a snippet declares, with its type"""
    types = {}
    for i in range(len(t) - 1):
        if t[i].kind != 'id' or not (t[i].text in PRIMITIVES or t[i].text[0].isupper()): continue
        k = i + 1
        if t[k].text == '<' and t[k].mark == 'gen': k = close(t, k, '<', '>') + 1
        array = False
        while k + 1 < len(t) and t[k].text == '[' and t[k + 1].text == ']': k, array = k + 2, True
        if k + 1 < len(t) and t[k].text == '...': k, array = k + 1, True
        if k + 1 < len(t) and t[k].kind == 'id' and t[k].text not in JAVA and t[k + 1].text in ('=', ';', ',', ')', ':'):
            at = i
            while at > 1 and t[at - 1].text == '.' and t[at - 2].kind == 'id' and t[at - 2].text[0].isupper(): at -= 2  # Outer.Inner
            types[k] = (t[i].text, array, ''.join(x.text for x in t[at:k]))
            while k + 3 < len(t) and t[k + 1].text == ',' and t[k + 2].kind == 'id' and t[k + 3].text in (',', ';', '='): k += 2; types[k] = (t[i].text, array, t[i].text + '[]' * array)
    return dict(sorted(types.items()))


def around(t, i, name='Outer'):
    """for a place inside a class body: the names declared before it in its member, the fields of the class, and its name; no
    fields where the member is static. Tokens without a class around them are the body of one"""
    opens, depth, j = [], 0, i - 1
    while j >= 0:
        if t[j].text == '}': depth += 1
        elif t[j].text == '{':
            if depth: depth -= 1
            else: opens.append(j)
        j -= 1
    start = 0
    for o in opens:
        k = o - 1
        while k >= 0 and t[k].text not in (';', '{', '}'): k -= 1
        head = next((x for x in range(k + 1, o) if t[x].text in ('class', 'interface', 'enum', 'record') and t[x + 1].kind == 'id'), None)
        if head is not None: start, name = o + 1, t[head + 1].text; break
    member, k, flat = start, start, []
    while k < len(t):
        if t[k].text in ('{', '('):
            z = close(t, k, t[k].text, {'{': '}', '(': ')'}[t[k].text])
            if k < i <= z: break
            if t[k].text == '{': member = z + 1
            k = z + 1; continue
        if t[k].text == '}' or k >= i: break
        if t[k].text == ';': member = k + 1
        k += 1
    k = start
    while k < len(t) and t[k].text != '}':
        if t[k].text in ('{', '('): k = close(t, k, t[k].text, {'{': '}', '(': ')'}[t[k].text]) + 1; flat.append(T('op', ';')) if t[k - 1].text == '}' else None; continue
        flat.append(t[k]); k += 1
    header = []
    for x in t[member:i]:
        if x.text in ('(', '{', '='): break
        header.append(x.text)
    fields, statement = {}, []
    for x in flat:
        if x.text == ';':
            if not any(y.text == 'static' for y in statement): fields.update(declared(statement + [x]))
            statement = []
        else: statement.append(x)
    return Scope(t[member:i], {}).step(i - member - 1), {} if 'static' in header else fields, name


def boxes(t):
    """Long[] whose elements are compared with null is long?[]"""
    def text(i, n): return [x.text for x in t[i:i + n]]
    may_be_null = {t[i].text for i in range(len(t) - 1) if t[i].kind == 'id' and t[i + 1].text == '[' and text(k := close(t, i + 1, '[', ']') + 1, 2) in (['==', 'null'], ['!=', 'null'])}
    for i in range(len(t) - 3):
        if t[i].text + '?' in TYPES and text(i + 1, 2) == ['[', ']'] and t[i + 3].text in may_be_null:
            if text(i + 4, 3) == ['=', 'new', t[i].text]: t[i + 6].text += '?'
            t[i].text += '?'


def arguments(t, i):
    """how many the call has whose bracket opens at i"""
    depth, commas = 0, 0
    for x in t[i:close(t, i)]:
        if x.kind == 'op': depth += (x.text in '([{') - (x.text in ')]}'); commas += x.text == ',' and depth == 1
    return commas + (t[i + 1].text != ')')


def substitute(t, types, classes):
    out, i, scope = [], 0, Scope(t, types)
    def put(kind, text, like=None, mark=None):
        x = T(kind, text, like.first if like else False, like.blank if like else False); x.mark = mark; out.append(x)
    def holder():
        """what stands before the dot that was put last"""
        if len(out) < 2: return None
        x = out[-2]
        if x.text == ')':
            k, depth = len(out) - 2, 0
            while k >= 0:
                depth += (out[k].text == ')') - (out[k].text == '(')
                if depth == 0: break
                k -= 1
            name = out[k - 1].text if k > 0 and out[k - 1].kind == 'id' and (k < 2 or out[k - 2].text != '.') else ''
            return types.get(name + '(', ('call', False, ''))
        return types.get(x.text) if x.kind == 'id' and (len(out) < 3 or out[-3].text != '.' or out[-4].text == 'this') else None
    while i < len(t):
        x, n, types = t[i], t[i + 1].text if i + 1 < len(t) else '', scope.step(i)
        dotted = bool(out) and out[-1].text == '.'
        if x.mark == 'declared': put('id', x.text, x); i += 1; continue
        if x.kind == 'op' and x.text == '@' and t[i + 1].kind == 'id':
            name, k = t[i + 1].text, i + 2
            while k + 1 < len(t) and t[k].text == '.' and t[k + 1].kind == 'id': name, k = name + '.' + t[k + 1].text, k + 2
            if k < len(t) and t[k].text == '(': k = close(t, k) + 1
            if name == 'Override': put('id', 'override', x, 'mod')
            elif name == 'Deprecated': put('raw', '[Obsolete]', x)
            elif name in ('SuppressWarnings', 'SafeVarargs') and k < len(t) and t[k].kind == 'line' and not t[k].first: k += 1  # what is said about it goes with it
            elif name not in ('SuppressWarnings', 'SafeVarargs', 'FunctionalInterface', 'Test'): put('raw', '[' + name + (''.join(y.text + ' ' * (y.text == ',') for y in t[i:k])[len(name) + 1:].replace('{', '').replace('}', '') if t[k - 1].text == ')' else '') + ']', x)
            i = k; continue
        if x.kind == 'id' and not dotted and x.text == 'org' and ''.join(y.text for y in t[i:i + 6]) == 'org.apache.lucene.':
            put('id', 'Lucene', x); i += 5
            while t[i].text == '.' and t[i + 1].text[0].islower(): put('op', '.'); put('id', t[i + 1].text.capitalize()); i += 2
            put('op', '.'); put('id', t[i + 1].text); i += 2; continue
        if x.kind == 'id' and not dotted:
            if x.text == 'throws':
                while t[i].text not in ('{', ';'): i += 1
                continue
            two = x.text + '.' + t[i + 2].text if n == '.' and i + 2 < len(t) else ''
            if two in ('Long.toString', 'Integer.toString') and arguments(t, i + 3) == 2: put('id', 'LongUtils.ToString', x); i += 3; continue
            if two == 'Arrays.binarySearch' and arguments(t, i + 3) == 2: put('id', 'Array.BinarySearch', x); i += 3; continue
            if two in STATIC: put('id', STATIC[two], x); i += 3; continue
            if x.text in ('addAttribute', 'getAttribute') and n == '(' and t[i + 3].text == '.' and t[i + 4].text == 'class': put('id', f'{x.text[0].upper()}{x.text[1:]}<{t[i + 2].text}>', x); i += 1; continue
            if x.text in NUMBER and n == '.':
                c = t[i + 2].text
                if c in CONSTANT: put('id', NUMBER[x.text] + '.' + ('Epsilon' if c == 'MIN_VALUE' and x.text in ('Float', 'Double') else CONSTANT[c]), x); i += 3; continue
                if c == 'BYTES': put('id', 'sizeof(' + NUMBER[x.text] + ')', x); i += 3; continue
            if two == 'System.out': put('id', 'DummySystem.@out', x); i += 3; continue
            if n == '.' and x.text[0].isupper() and i + 4 < len(t) and t[i + 2].text == 'values' and t[i + 3].text == '(' and t[i + 4].text == ')' and x.text not in types: put('id', f'Enum.GetValues<{x.text}>()', x); i += 5; continue
            if n == '.' and x.text[0].isupper() and i + 6 < len(t) and t[i + 2].text[0].isupper() and not t[i + 2].text.isupper() and [y.text for y in t[i + 3:i + 7]] == ['.', 'values', '(', ')']: put('id', f'Enum.GetValues<{x.text}.{t[i + 2].text}>()', x); i += 7; continue
            if x.text in ('expectThrows', 'assertThrows') and n == '(' and t[i + 3].text == '.' and t[i + 4].text == 'class':
                e = TYPES.get(t[i + 2].text, t[i + 2].text); put('id', f'ExpectThrows<{e}>', x); put('op', '('); put('id', f'typeof({e})'); i += 5; continue
            if n == '.' and i + 2 < len(t) and t[i + 2].text == 'class': put('id', f'typeof({TYPES.get(x.text, x.text)})', x); i += 3; continue
            if two == 'Map.Entry' and t[i + 3].mark == 'gen': put('id', 'KeyValuePair', x); i += 3; continue
            if x.text == 'Class' and n == '<' and t[i + 1].mark == 'gen': put('id', 'Type', x); i = close(t, i + 1, '<', '>') + 1; continue
            if x.text == 'Entry' and 'Map.Entry' in taken and t[i + 1].mark == 'gen': put('id', 'KeyValuePair', x); i += 1; continue
            if x.text == 'super': put('id', 'base', x); i += 1; continue
            if x.text == 'PrintStream' and n == '(' and i and t[i - 1].text == 'new' and arguments(t, i + 1) == 3:  # stream, flush, encoding
                end = close(t, i + 1); commas, deep = [], 0
                for k in range(i + 2, end):
                    deep += (t[k].text in ('(', '[', '{')) - (t[k].text in (')', ']', '}'))
                    if t[k].text == ',' and not deep and not t[k].mark: commas.append(k)
                put('id', 'System.IO.StreamWriter', x); put('op', '('); out.extend(substitute(t[i + 2:commas[0]], types, classes)); put('op', ','); out.extend(substitute(t[commas[1] + 1:end], types, classes)); put('op', ')'); put('op', '.'); put('id', 'WithFlush'); put('op', '('); put('op', ')'); i = close(t, i + 1) + 1; continue
            if x.text == 'UTF_8' and x.text not in types: put('id', 'Encoding.UTF8', x); i += 1; continue
            if x.text == 'AssertionError' and i and t[i - 1].text == 'new': put('id', 'InvalidOperationException', x); i += 1; continue
            if x.text == 'instanceof': put('op', 'is', x); i += 1; continue
            if x.text == 'synchronized' and n == '(': put('id', 'lock', x); i += 1; continue
            if x.text == 'Occur' and (n == '.' or i): put('id', 'BooleanClause.Occur', x); i += 1; continue
            if x.text == 'Field' and n != '.': put('id', 'Lucene.Document.Field', x); i += 1; continue
            if x.text in (*NUMBER, 'Boolean') and i + 1 < len(t) and t[i + 1].kind == 'id' and t[i + 1].text not in JAVA: put('id', TYPES.get(x.text, x.text) + '?', x); i += 1; continue
            if x.text in TYPES and n != '.' and not (i and t[i - 1].text == 'class'): put('id', TYPES[x.text], x); i += 1; continue
            if x.text in JAVA or x.text in MODIFIERS: put('id', x.text, x); i += 1; continue
            if x.mark != 'delegate' and (n == '(' or n == '<' and t[i + 1].mark == 'gen') and x.text[0].islower() and not (out and out[-1].text == 'new'): put('id', METHOD.get(x.text, x.text[0].upper() + x.text[1:]), x); i += 1; continue
            text = lambda k: 0 <= k < len(t) and t[k].kind == 'str'
            if types.get(x.text, ('', True))[:2] in (('float', False), ('double', False), ('boolean', False), ('Float', False), ('Double', False), ('Boolean', False)) and (i > 1 and t[i - 1].text == '+' and text(i - 2) and n in ('+', ')', ';', ',') or n == '+' and text(i + 2) and t[i - 1].text in ('+', '(', ',', 'return', '=')):
                put('id', f'JavaText.Format({x.text})', x); i += 1; continue
            put('id', '@' + x.text if x.text in KEYWORDS else x.text, x); i += 1; continue
        if x.kind == 'id' and dotted:
            h = holder(); collection = bool(h) and (h[0] in COLLECTIONS and not h[1])
            before = ' '.join(y.text for y in out[-5:-1])
            if before.endswith('( )') and re.search(r'(?:Leaves|Clauses|GetChildren|Disjuncts) \( \)$', before): collection = True
            if x.text == 'length' and n != '(':
                put('id', 'length' if h and not h[1] and (h[0] in REFS or h[0][:1].isupper() and h[0] not in ('String', 'CharSequence')) else 'Length', x); i += 1; continue
            if n == '(' and t[i + 2].text == ')':
                if x.text == 'size' and collection: put('id', 'Count', x); i += 3; continue
                if x.text == 'clone' and h and h[1] and out[-2].kind == 'id':  # an array: C# gives an object back
                    k = len(out) - 4 if len(out) > 3 and out[-4].text == 'this' and out[-3].text == '.' else len(out) - 2
                    out[k:k] = [T('op', '('), T('op', '('), T('id', TYPES.get(h[0], h[0]) + '[]' * h[2].count('[]')), T('op', ')')]; put('id', 'Clone', x); put('op', '('); put('op', ')'); put('op', ')'); i += 3; continue
                if x.text in ('getKey', 'getValue') and h and h[0] == 'Entry': put('id', x.text[3:], x); i += 3; continue
                if x.text == 'length' and h and h[0] == 'String': put('id', 'Length', x); i += 3; continue
                if h and h[0].endswith('Buffer') and x.text in ('array', 'arrayOffset', 'limit', 'position', 'remaining', 'hasRemaining', 'capacity'): put('id', x.text[0].upper() + x.text[1:], x); i += 3; continue
            if x.text == 'checkIndex' and n == '(' and h and h[0] == 'CheckIndex': put('id', 'DoCheckIndex', x); i += 1; continue  # not the name of its class
            if x.text == 'remove' and n == '(' and collection and h[0] in MAPS and len(out) > 2 and out[-3].text not in (';', '{', '}', ')'):
                put('id', 'RemoveAt', x); i += 1; continue  # it gives the removed value back
            if x.text == 'get' and n == '(' and collection and h[0] in MAPS and not re.search(r',(Integer|Long|Float|Double|Boolean|Short|Byte|Character)>$', h[2]):
                put('id', 'GetValueOrDefault', x); i += 1; continue  # null for a missing key, as in Java
            if x.text == 'get' and n == '(' and collection:
                k = close(t, i + 1); out.pop(); put('op', '['); out.extend(substitute(t[i + 2:k], types, classes)); put('op', ']'); i = k + 1; continue
            if n == '(' and (x.text, arguments(t, i + 1)) in (('substring', 2), ('append', 3)) and not types.get(t[i + 2].text, ('', False))[1]: put('id', x.text[0].upper() + x.text[1:] + 'FromTo', x); i += 1; continue
            if x.text == 'toArray' and n == '(' and t[i + 2].text in ('new',) or x.text == 'toArray' and n == '(' and '::' in [y.text for y in t[i + 2:close(t, i + 1)]]:
                put('id', 'ToArray', x); put('op', '('); put('op', ')'); i = close(t, i + 1) + 1; continue
            if x.mark != 'delegate' and (n == '(' or n == '<' and t[i + 1].mark == 'gen' and x.text[0].islower()): put('id', METHOD.get(x.text, x.text[0].upper() + x.text[1:]), x); i += 1; continue
            put('id', '@' + x.text if x.text in KEYWORDS else x.text, x); i += 1; continue
        if x.text == '::' and len(out) > 0 and t[i + 1].text == 'sum' and t[i - 1].text in ('Long', 'Integer', 'Double'): out.pop(); put('id', '(a, b) => a + b', x); i += 2; continue
        if x.text == '::' and out and out[-1].kind == 'id' and out[-1].text[0].isupper() and re.match(r'(is|has|get)[A-Z]|(size|length|name|cost|docID|toString|ramBytesUsed|maxDoc|numDocs|trim|close|getKey|getValue)$', t[i + 1].text):
            n = t[i + 1].text; out.pop(); put('id', 'x', x); put('op', '=>'); put('id', 'x'); put('op', '.'); put('id', METHOD.get(n, n[0].upper() + n[1:])); put('op', '('); put('op', ')'); i += 2; continue  # an instance method of the argument
        if x.text == '::' and out and (out[-1].text in (')', ']', 'this') or out[-1].kind == 'id' and out[-1].text[0].islower() and '.' not in out[-1].text) and t[i + 1].text != 'new':
            put('op', '.', x); n = t[i + 1].text; put('id', METHOD.get(n, n[0].upper() + n[1:])); i += 2; continue
        if x.text in ('==', '!=') and n == 'null' and i and t[i - 1].kind == 'id' and types.get(t[i - 1].text, ('',))[0] in ('AtomicInteger', 'AtomicLong', 'AtomicBoolean'):
            put('op', 'is' if x.text == '==' else 'is not', x); i += 1; continue  # the operator of Long and others compares the values and fails for null
        if x.text == '->': put('op', '=>', x)
        elif x.text == '...':
            put('op', '[]', x); k = len(out) - 1; depth = 0
            while k > 0 and (depth or out[k - 1].text not in ('(', ',')): k -= 1; depth += (out[k].text == '>') - (out[k].text == '<')
            out.insert(k, T('id', 'params'))
        elif x.mark == 'wild':
            if n in ('extends', 'super'): i += 2; continue
            put('id', 'object', x)
        elif x.kind == 'num' and re.fullmatch('0[xX][89a-fA-F][0-9a-fA-F]{7}', x.text) and not (len(out) > 2 and out[-1].text == ')' and out[-3].text == '('): put('num', f'unchecked((int){x.text})', x)  # a negative int in Java, a uint here
        elif x.kind == 'num': put('num', re.sub(r'\.(?=[FDL]?$)', '.0', re.sub('[fdl]$', lambda m: m.group().upper(), x.text)) if not x.text.lower().startswith('0x') else x.text, x)
        elif x.kind == 'text':
            lines = x.text[3:-3].split('\n')[1:]; pad = min((len(l) - len(l.lstrip()) for l in lines if l.strip()), default=0)
            body = '\n'.join(l[pad:].rstrip() for l in lines); put('str', '"' + re.sub(r'(\\.)|"', lambda m: m.group(1) or '\\"', re.sub(r'\\\n', '', body)).replace('\n', '\\n') + '"', x)
        else: out.append(x)
        i += 1
    return out


def iterators(t):
    """it.hasNext() and it.next(), where each hasNext() has one next(). What stays as it is does not compile"""
    calls = {}
    for i in range(len(t) - 4):
        if t[i].kind == 'id' and t[i + 2].text in ('hasNext', 'next') and [x.text for x in (t[i + 1], t[i + 3], t[i + 4])] == ['.', '(', ')']: calls.setdefault(t[i].text, []).append(i + 2)
    for i in sorted((i for c in calls.values() if [t[i].text for i in c] == ['hasNext', 'next'] * (len(c) // 2) for i in c), reverse=True):
        if t[i].text == 'hasNext': t[i].text = 'moveNext'
        else: t[i].text = 'Current'; del t[i + 1:i + 3]


def catches(t):
    """catch (A | B e) { .. }: catch (Exception e) when (e is A or B)"""
    for i in range(len(t) - 4, -1, -1):
        if t[i].text != 'catch' or t[i + 1].text != '(': continue
        k = close(t, i + 1); parts, j = [[]], i + 2
        while j < k - 1:
            if t[j].text == '@': j += 2; j = close(t, j) + 1 if t[j].text == '(' else j; continue
            if t[j].text == '|': parts.append([])
            elif t[j].text != 'final': parts[-1].append(t[j])
            j += 1
        if len(parts) < 2: continue
        kinds = [TYPES.get(part[-1].text, part[-1].text) for part in parts]; parts = [part for n, part in enumerate(parts) if kinds[n] not in kinds[:n] and (kinds[n] == 'Exception' or 'Exception' not in kinds)]  # NoSuchFile and FileNotFound are one here, and an AssertionError is an Exception
        if len(parts) == 1: t[i + 2:k - 1] = parts[0]; continue
        test = [x for n, part in enumerate(parts) for x in ([T('op', 'or')] if n else []) + part]
        t[i + 2:k + 1] = [T('id', 'Exception'), t[k - 1], t[k], T('op', 'when'), T('op', '('), T('id', t[k - 1].text), T('op', 'is'), *test, T('op', ')')]


def arrays(t):
    """long[] a = {1, 2} takes the type along, and new long[a][b] fills its rows in a loop, where it is a statement"""
    i = 0
    while i < len(t) - 6:
        if t[i].kind == 'id' and t[i + 1].text == '[' and t[i + 2].text == ']' and (t[i].text in PRIMITIVES or t[i].text[0].isupper()):
            k = i + 1
            while t[k].text == '[' and t[k + 1].text == ']' and k + 4 < len(t): k += 2
            made = i and t[i - 1].text == 'new' and t[k].text == '{' and k > i + 3
            if made or t[k].kind == 'id' and t[k + 1].text == '=' and t[k + 2].text == '{':
                sizes, m, depth = (k - i - 1) // 2, k if made else k + 2, 0
                while True:
                    x = t[m]
                    if x.text == '{' and x.kind == 'op':
                        depth += 1
                        if depth <= sizes and t[m - 1].text in ('=', '{', ','):  # not the one a new stands before
                            put = [T('id', 'new'), T('id', t[i].text)] + [T('op', c) for c in '[]' * (sizes - depth + 1)]; put[0].first, x.first = x.first, False
                            t[m:m] = put; m += len(put)
                    elif x.text == '}' and x.kind == 'op':
                        depth -= 1
                        if depth == 0: break
                    m += 1
        if t[i].text == '=' and t[i + 1].text == 'new' and t[i + 2].kind == 'id' and t[i + 3].text == '[' and t[i + 4].text != ']' and t[i - 1].kind == 'id':
            a = close(t, i + 3, '[', ']')
            if t[a + 1].text == '[' and t[a + 2].text != ']':
                b = close(t, a + 1, '[', ']'); start = i
                while start > 0 and t[start - 1].text not in (';', '{', '}') and t[start - 1].kind not in ('doc', 'line', 'block'): start -= 1
                if t[b + 1].text == ';' and not any(x.text in ('private', 'public', 'protected', 'static') for x in t[start:i]):
                    used = {x.text for x in t if x.kind == 'id'}; row = next(n for n in ['row'] + [f'row{c}' for c in range(1, 99)] if n not in used)
                    name = [T(x.kind, x.text) for x in (t[i - 3:i] if t[i - 2].text == '.' else t[i - 1:i])]; copy = lambda: [T(x.kind, x.text) for x in name]
                    size = t[a + 2:b]; del t[a + 2:b]; end = a + 4
                    t[end:end] = scan(f'\nfor (int {row} = 0; {row} < ')[:] + copy() + [T('op', '.'), T('id', 'length'), T('op', ';')] + scan(f'{row}++) {{') + copy() + scan(f'[{row}] = new {t[i + 2].text}[') + size + scan(']; }')
                    for x in t[end + 1:]:
                        if x.text == '}': break
                        x.first = x.first and False
        i += 1


def literals(t):
    """A.B.class is one name before .class, as X.class is"""
    for i in range(len(t) - 3, 1, -1):
        if t[i].text == '.' and t[i + 1].text == 'class' and t[i - 1].kind == 'id' and t[i - 2].text == '.' and t[i - 1].text[0].isupper():
            k = i - 1
            while k > 1 and t[k - 1].text == '.' and t[k - 2].kind == 'id' and t[k - 2].text[0].isupper(): k -= 2
            t[k].text = ''.join(x.text for x in t[k:i]); del t[k + 1:i]


def closers(t):
    """Closeable c = () -> ..: a lambda is no IDisposable, WrapperUtils makes one of it"""
    for i in range(len(t) - 7, -1, -1):
        if t[i].text in ('Closeable', 'AutoCloseable') and t[i + 1].kind == 'id' and t[i + 2].text == '=' and (t[i + 3].text == '(' and t[close(t, i + 3) + 1].text == '->' or t[i + 4].text == '::'):
            e, depth = i + 3, 0
            while t[e].text != ';' or depth: depth += (t[e].text in ('(', '{')) - (t[e].text in (')', '}')); e += 1
            t.insert(e, T('op', ')')); t[i + 3:i + 3] = [T('id', 'WrapperUtils'), T('op', '.'), T('id', 'create'), T('op', '(')]


def wildcards(t):
    """X<?> is the X without type arguments where there is one: an X<object> is never what an X<float[]> is"""
    for i in range(len(t) - 4, -1, -1):
        if t[i].text in plain and t[i + 1].text == '<' and t[i + 1].mark == 'gen' and t[i + 2].text == '?' and t[i + 3].text == '>': del t[i + 1:i + 4]


def unchecked(t):
    """try { .. } catch (IOException e) { throw new UncheckedIOException(e); }: C# has no checked exceptions, so only what is in it"""
    for i in range(len(t) - 12, -1, -1):
        if t[i].text == 'try' and t[i + 1].text == '{':
            z = close(t, i + 1, '{', '}')
            if [x.text for x in t[z + 1:z + 5]] == ['catch', '(', 'IOException', t[z + 4].text] and [x.text for x in t[z + 5:z + 15]] == [')', '{', 'throw', 'new', 'UncheckedIOException', '(', t[z + 4].text, ')', ';', '}'] and (z + 15 >= len(t) or t[z + 15].text not in ('catch', 'finally')):
                t[i + 2].first, t[i + 2].blank = t[i].first, t[i].blank; del t[z:z + 15]; del t[i:i + 2]


def packages(t):
    """java.util.Set is Set, and new X(e) of a caught e takes its message along"""
    for i in range(len(t) - 4, -1, -1):
        if t[i].kind == 'id' and t[i].text in ('java', 'javax') and t[i + 1].text == '.' and (i == 0 or t[i - 1].text != '.'):
            k = i
            while k + 2 < len(t) and t[k].text[0].islower() and t[k + 1].text == '.': k += 2
            if t[k].kind == 'id' and t[k].text[0].isupper(): t[k].first, t[k].blank = t[i].first, t[i].blank; del t[i:k]
    for i in range(len(t) - 4, -1, -1):
        if t[i].text == 'Assert' and t[i + 1].text == '.' and t[i + 2].text.startswith('assert'): t[i + 2].first, t[i + 2].blank = t[i].first, t[i].blank; del t[i:i + 2]
    scope, wraps = Scope(t, {}), []
    for i in range(len(t) - 4):
        if t[i].text == 'new' and re.search('(Exception|Error)$', t[i + 1].text) and t[i + 2].text == '(' and t[i + 3].kind == 'id' and t[i + 4].text == ')' and re.search('(Exception|Error|Throwable)$', scope.step(i + 3).get(t[i + 3].text, ('',))[0]) and t[i + 1].text not in ('ThreadInterruptedException', 'MergeException'): wraps.append(i + 3)
    for i in reversed(wraps): t[i:i] = [T('id', t[i].text), T('op', '.'), T('id', 'Message'), T('op', ',')]


def rethrows(t):
    """catch (Throwable t) { .. throw t; }: throw; keeps the stack"""
    for i in range(len(t) - 4, -1, -1):
        if t[i].text != 'catch' or t[i + 1].text != '(': continue
        k = close(t, i + 1); name, e = t[k - 1].text, close(t, k + 1, '{', '}')
        if any(t[m].text == name and t[m + 1].text == '=' for m in range(k, e)): continue
        for m in range(e - 2, k, -1):
            if t[m].text == 'throw' and t[m + 1].text == name and t[m + 2].text == ';' and not any(y.text in ('->', 'class') for y in t[k:m]): del t[m + 1]


def resources(t):
    """try (r) { .. } catch (..) { .. }: the resources are closed before the catch block runs, as if they stood in a try of their own"""
    for i in range(len(t) - 4, -1, -1):
        if t[i].text == 'try' and t[i + 1].text == '(':
            e = close(t, close(t, i + 1) + 1, '{', '}')
            if e + 1 < len(t) and t[e + 1].text in ('catch', 'finally'):
                t[e + 1:e + 1] = [T('op', '}')]; t[i:i] = [T('id', 'try', t[i].first, t[i].blank), T('op', '{')]; t[i + 2].blank = False


def formats(t):
    """String.format("%d of %.2f", ..) and "..".formatted(..): the pattern of C#"""
    def pattern(text, at):
        def one(m):
            flags, width, digits, kind = m.groups()
            if kind in '%n': return '%' if kind == '%' else '\\n'
            left, zeros, comma = '-' in flags, '0' in flags, ',' in flags
            style = {'f': f'{"N" if comma else "F"}{digits or 6}', 'e': f'e{digits or 6}', 'x': 'x', 'X': 'X', 'd': 'N0' if comma else ''}.get(kind, '')
            if zeros and width: style, width = (f'D{width}' if kind == 'd' else f'{kind}{width}' if kind in 'xX' else '0' * (int(width) - int(digits or 6) - 1) + '.' + '0' * int(digits or 6)), ''
            at[0] += 1
            return '{' + str(at[0] - 1) + (f',{"-" * left}{width}' if width else '') + (f':{style}' if style else '') + '}'
        return re.sub(r'%([-0,+ #]*)(\d*)(?:\.(\d+))?([dsfxXecb%n])', one, text.replace('{', '{{').replace('}', '}}'))
    for i in range(len(t) - 5):
        if t[i].text == 'String' and t[i + 1].text == '.' and t[i + 2].text == 'format' and t[i + 3].text == '(':
            k = i + 4 if t[i + 4].kind == 'str' else i + 8 if i + 8 < len(t) and t[i + 4].text == 'Locale' and t[i + 7].text == ',' else None
        elif t[i].text == '.' and t[i + 1].text == 'formatted' and t[i - 1].kind == 'str': k = i - 1
        else: continue
        at = [0]
        while k is not None and k < len(t) and t[k].kind == 'str':
            t[k].text = pattern(t[k].text, at)
            if k + 2 < len(t) and t[k + 1].text == '+' and t[k + 2].kind == 'str': k += 2
            else: break


def functional(t):
    """a nested interface with one method, which ours does not have as an interface, is a delegate here"""
    opens, places = 0, []
    for i, x in enumerate(t):
        if x.kind == 'op': opens += (x.text == '{') - (x.text == '}')
        elif x.kind == 'id' and x.text == 'interface' and opens and t[i - 1].text != '@' and t[i + 1].text not in existing: places.append(i)
    for i in reversed(places):
        b = i + 2
        if t[b].text == '<' and t[b].mark == 'gen': b = close(t, b, '<', '>') + 1
        if t[b].text != '{': continue
        e = close(t, b, '{', '}'); body = [y for y in t[b + 1:e] if y.kind not in ('doc', 'line', 'block')]
        p = next((n for n, y in enumerate(body) if y.text == '('), 0)
        if p < 2 or body[-1].text != ';' or body[0].text == '<' or sum(y.text == ';' for y in body) != 1 or any(y.text in ('{', '=', 'default', 'static', '@') for y in body): continue
        DELEGATES[t[i + 1].text] = body[p - 1].text
        word = T('id', 'delegate', t[i].first, t[i].blank); word.mark = 'declared'
        for y in body: y.first = y.blank = False
        t[i:e + 1] = [word, *body[:p - 1], *t[i + 1:b], *body[p:close(body, p) + 1], body[-1]]


def delegates(t, types):
    """Java's functional interfaces are delegates here: r.run() is r()"""
    scope, found = Scope(t, types), []
    for i in range(1, len(t) - 2):
        near = scope.step(i)
        if t[i].text == '.' and t[i + 2].text == '(' and t[i - 1].text in near and (i < 2 or t[i - 2].text != '.' or t[i - 3].text == 'this') and DELEGATES.get(near[t[i - 1].text][0]) == t[i + 1].text and not near[t[i - 1].text][1]: found.append(i)
    for i in reversed(found): t[i - 1].mark = 'delegate'; del t[i:i + 2]


def loops(t):
    """for (T x : xs), try (X x = ...; Y y = ...), assert c : m"""
    i = 0
    while i < len(t):
        if t[i].kind == 'id' and t[i].text == 'for' and t[i + 1].text == '(':
            k, depth = close(t, i + 1), 0
            for j in range(i + 2, k):
                if t[j].text in '([': depth += 1
                elif t[j].text in ')]': depth -= 1
                elif depth == 0 and t[j].text in (';', '?'): break
                elif depth == 0 and t[j].text == ':': t[i].text = 'foreach'; t[j].kind, t[j].text = 'op', 'in'; break
        if t[i].kind == 'id' and t[i].text == 'try' and t[i + 1].text == '(':
            k, depth, t[i].text = close(t, i + 1), 0, 'using'
            for j in range(k - 1, i + 1, -1):
                if t[j].text in (')', '}'): depth += 1
                elif t[j].text in ('(', '{') : depth -= 1
                elif depth == 0 and t[j].text == ';':
                    if j == k - 1: del t[j]
                    else: t[j:j + 1] = [T('op', ')'), T('id', 'using', True), T('op', '(')]
        if t[i].kind == 'id' and t[i].text == 'assert' and t[i + 1].text not in ('=', '.', '('  if False else '='):
            k, depth, colon = i, 0, None
            while t[k].text != ';' or depth:
                if t[k].text in ('(', '{', '['): depth += 1
                elif t[k].text in (')', '}', ']'): depth -= 1
                elif t[k].text == ':' and depth == 0 and colon is None and not any(y.text == '?' for y in t[i:k]): colon = k
                k += 1
            c, m = t[i + 1:colon or k], t[colon + 1:k] if colon else None
            message = m or [T('str', '"' + ''.join(y.text for y in c).replace('\\', '\\\\').replace('"', '\\"') + '"')]
            new = [T('id', 'if', t[i].first, t[i].blank), T('op', '('), T('id', 'Asserts'), T('op', '.'), T('id', 'Enabled'), T('op', '&&'), T('op', '!'), T('op', '(')] + c + [T('op', ')'), T('op', ')'), T('id', 'throw'), T('id', 'new'), T('id', 'InvalidOperationException'), T('op', '(')] + message + [T('op', ')'), T('op', ';')]
            t[i:k + 1] = new
        i += 1
    return t


def modifiers(t, inside, kind='class'):
    """turns the modifiers of members and classes round, and the parts of a class header. Where the body belongs to: a class with
    a base ('class'), one without ('plain'), an anonymous class ('sealed', 'sealed plain' when its base is an interface)"""
    i, start = 0, True
    stack, classes = [kind if inside else 'code'], []
    while i < len(t):
        x = t[i]
        if start and stack[-1] != 'code' and x.kind in ('id', 'raw'):
            k, mods = i, []
            while k < len(t) and (t[k].kind == 'raw' or t[k].text in MODIFIERS or t[k].text == 'override' and t[k].mark == 'mod' or t[k].kind in ('line', 'doc', 'block')):
                if t[k].kind == 'id': mods.append(t[k].text)
                k += 1
            e, depth = k, 0
            while e < len(t) and not (t[e].text in ('{', ';', '=', '(') and depth == 0):
                e += 1
            head, stop = t[k:e], t[e].text if e < len(t) else ''
            keep = [y for y in t[i:k] if y.kind in ('raw', 'line', 'doc', 'block')]
            word, based = head[0].text if head else '', False
            if word in ('class', 'interface', 'enum', 'record'):
                new = [m for m in mods if m in ('public', 'protected', 'private')] or (['internal'] if True else [])
                if new == ['protected']: new.append('internal')  # Java's package, which has the tests, sees it
                if 'abstract' in mods: new.append('abstract')
                if 'final' in mods and word == 'class': new.append('sealed')
                if word == 'enum':  # C#'s implement nothing
                    cut = next((i for i, y in enumerate(head) if y.text == 'implements'), len(head)); del head[cut:]
                for y in head:
                    if y.text == 'extends' and word == 'class': based = True
                    if y.text in ('extends', 'implements'): y.kind, y.text = 'op', ':' if not any(z.text == ':' for z in head[:head.index(y)]) else ','
                if word == 'record' and stop == '(' and (after := close(t, e) + 1) < len(t) and t[after].text == 'implements': t[after].kind, t[after].text = 'op', ':'
                kind = 'interface' if word == 'interface' else ('sealed' if based else 'sealed plain') if 'sealed' in new else 'class' if based else 'plain'
                if len(head) > 1: classes.append((len(stack), head[1].text))
            elif word == 'delegate': new, kind = [m for m in mods if m in ('public', 'protected', 'private')] or ['internal'], 'code'
            else:
                access = [m for m in mods if m in ('public', 'protected', 'private')] or ['internal'] if stack[-1] != 'interface' else []
                method = stop == '('
                name = head[-1].text if head else ''
                ctor = method and len(head) == 1
                new = access + (['static'] if 'static' in mods else [])
                if 'abstract' in mods: new.append('abstract')
                if 'override' in mods and (stack[-1] in ('class', 'sealed') or name in ('ToString', 'Equals', 'GetHashCode')): new += (['sealed'] if 'final' in mods else []) + ['override']
                elif method and not ctor and 'sealed' not in stack[-1] and stack[-1] != 'interface' and not set(mods) & {'static', 'private', 'final', 'abstract'}: new.append('virtual')
                if not method and 'final' in mods: new.append('readonly')
                if 'volatile' in mods: new.append('volatile')
                if ctor and 'private' in new and len(classes) > 1: new[new.index('private')] = 'internal'  # Java's outer class may call it
                if ctor: head[0].text = name
                kind = 'code'
                if mods == ['static'] and not head and stop == '{' and classes: new, head = ['static'], [T('id', classes[-1][1]), T('op', '('), T('op', ')')]
            first = t[i].first or True
            made = [T('id', m) for m in new if not (new == ['internal'] and word == '')]
            if not made and head: head[0].first = True
            if made: made[0].first, made[0].blank = first, t[i].blank if not keep else False
            t[i:e] = keep + made + head
            i += len(keep) + len(made) + len(head)
            start = False
            pending = kind
            # up to the body
            while i < len(t) and t[i].text not in ('{', ';'):
                if t[i].text == '(': i = close(t, i)
                elif t[i].text == '=':
                    depth = 0
                    while t[i].text != ';' or depth:
                        if t[i].text in ('(', '{', '['): depth += 1
                        elif t[i].text in (')', '}', ']'): depth -= 1
                        i += 1
                    break
                i += 1
            if i < len(t) and t[i].text == '{' and word == 'enum': stack.append('enum'); start = False  # its constants come first
            elif i < len(t) and t[i].text == '{': stack.append(pending); start = pending != 'code'
            else: start = True
            i += 1
            continue
        if x.text == '{': stack.append('code')
        elif x.text == ';' and stack[-1] == 'enum': stack[-1] = 'plain'; start = True
        elif x.text == '}':
            if len(stack) > 1: stack.pop()
            while classes and classes[-1][0] >= len(stack): classes.pop()
            start = stack[-1] not in ('code', 'enum')
        i += 1
    return [y for y in t if not (y.kind == 'id' and y.text == 'final')]


def doc(text):
    lines = [re.sub(r'^\s*\*? ?', '', l).rstrip() for l in text[3:-2].split('\n')]
    lines = [l for l in lines]
    while lines and not lines[0]: lines.pop(0)
    while lines and not lines[-1]: lines.pop()
    k = next((i for i, l in enumerate(lines) if l.startswith('@')), len(lines))
    out = ['/// <summary>'] + ['/// ' + l for l in lines[:k]] if k else []
    while len(out) > 1 and out[-1] == '/// ': out.pop()
    if out: out.append('/// </summary>')
    for tag in re.split(r'\n(?=@)', '\n'.join(lines[k:])) if k < len(lines) else []:
        name, _, rest = tag.partition(' ')
        rest = rest.strip()
        if name == '@param': p, _, d = rest.partition(' '); s = f'<param name = "{p}">{d}</param>'
        elif name == '@return': s = f'<returns>{rest}</returns>'
        elif name == '@throws': p, _, d = rest.partition(' '); s = f'<exception cref = "{p}">{d}</exception>'
        else: s = f'<remarks>{tag.strip()}</remarks>'
        out += ['/// ' + l.strip() for l in s.split('\n')]
    return out


def chained(lines):
    """this(...) and super(...) at the start of a constructor go into its head; a comment before them stays"""
    i = 0
    while i + 2 < len(lines):
        if lines[i + 1].strip() == '{' and re.match(r'\s*(?:(?:public|protected|internal|private) )?[A-Z]\w*\(.*\)$', lines[i]):
            k = i + 2
            while k < len(lines) - 1 and lines[k].strip().startswith('//'): k += 1
            m = re.match(r'\s*(this|base)(\(.*\));( //.*)?$', lines[k])
            if m:
                if m.group(2) != '()' or m.group(1) == 'this': lines[i] += f' : {m.group(1)}{m.group(2)}'
                del lines[k]
                if not lines[k].strip(): del lines[k]
        i += 1
    return lines


def queries(lines):
    """our Query compares with Equals(Query), its Equals(object) is sealed"""
    inside = []
    for i, l in enumerate(lines):
        if not l.strip(): continue
        depth = len(l) - len(l.lstrip())
        while inside and depth <= inside[-1][0] and l.strip() != '{': inside.pop()
        m = re.search(r'\bclass \w+[^:]*(?:: ([\w.]+))?', l)
        if m and not l.strip().startswith('//'): inside.append((depth, bool(m.group(1)) and m.group(1).endswith('Query')))
        elif inside and inside[-1][1]: lines[i] = re.sub(r'(public override bool Equals\()object ', r'\1Query ', l)
    return lines


def lift(t, types, given=(), owner='Outer'):
    """takes anonymous classes out: new X(args) { ... } becomes new AnonymousX(captured), the class follows as text"""
    lifted, i = [], 0
    while i < len(t):
        if t[i].kind == 'id' and t[i].text == 'new' and t[i + 1].kind == 'id' and (t[i + 1].text[0].isupper()):
            k = i + 2
            while t[k].text == '.': k += 2
            if t[k].text == '<' : k = close(t, k, '<', '>') + 1
            if t[k].text == '(' and close(t, k) + 1 < len(t) and t[close(t, k) + 1].text == '{':
                a = close(t, k); z = close(t, a + 1, '{', '}')
                base, args, body = t[i + 1:k], t[k + 1:a], t[a + 2:z]
                own, (local, fields, outer) = declared(body), around(t, i, owner)
                up = next(n for n in ('pclass', 'aclass', 'bclass', 'cclass') if n not in given)  # the instance around this one
                whole = False
                for part in (args, body):
                    m = 0
                    while m < len(part):
                        if part[m].text == 'this' and (part is args or m > 1 and part[m - 1].text == '.' and part[m - 2].text[0].isupper()):
                            if part is body: del part[m - 2:m]; m -= 2
                            part[m].text = up; whole = True
                        m += 1
                names = [(m, y) for part in (body, args) for m, y in enumerate(part) if y.kind == 'id' and not (m and part[m - 1].text in ('.', '::')) and not (m + 1 < len(part) and part[m + 1].text == '(')]
                used = [n for n in dict.fromkeys(y.text.split('.')[0] for _, y in names) if n not in own and n != up and (n in local or n in given and n not in fields)]
                reached = [y for _, y in names if y.text in fields and y.text not in own and y.text not in used]
                types = {**types, **{n: local[n] for n in used if n in local}}
                for y in reached: y.text = up + '.' + y.text
                stem = 'Anonymous' + re.sub(r'\W', '', base[0].text)
                name = next(n for n in [stem] + [stem + str(j) for j in range(1, 1000)] if n not in taken)
                taken.add(name)
                lifted.append((name, base, args, body, ([(outer, up)] if reached or whole else []) + [(types[n][2], n) for n in used]))
                call = [T('id', 'new'), T('id', name), T('op', '(')]
                for j, n in enumerate((['this'] if reached or whole else []) + used): call += ([T('op', ',')] if j else []) + [T('id', n)]
                call[0].first = t[i].first
                t[i:z + 1] = call + [T('op', ')')]
        i += 1
    return lifted


CONTROL = {'if', 'for', 'foreach', 'while', 'switch', 'catch', 'using', 'lock'}


def show(t, level):
    lines, cur, stack, pad = [], '', [('block', 0, level)], level
    depth, control, single, after = 0, False, 0, False
    previous = None

    def flush():
        nonlocal cur, single
        if cur.strip(): lines.append('    ' * (pad + single) + cur.strip())
        cur, single = '', 0

    def space(a, b):
        if a is None or not cur or cur.endswith(' '): return ''
        x, y = a.text, b.text
        if a.mark == 'gen' and x == '<' or b.mark == 'gen' or a.mark == 'cast' or a.mark == 'unary': return ''
        if x in ('(', '[', '.', '!', '~', '@') or y in (')', ']', ',', ';', '.', '[', '[]'): return ''
        if y == '(': return ' ' if x in CONTROL | {'return', 'throw', 'in', 'is', 'case', 'else', '=>', ','} or a.kind == 'op' and x not in (')', ']', '>') else ''
        if y in ('++', '--') and (a.kind == 'id' or x in (']', ')')): return ''
        if x in ('++', '--') and b.kind == 'id': return ''
        if x == '::' or y == '::': return ''
        if y == ':' and b.mark == 'label': return ''
        return ' '

    # casts and unary signs
    for i, x in enumerate(t):
        if x.text == '(' and x.kind == 'op' and i + 2 < len(t):
            k = close(t, i)
            inner = t[i + 1:k]
            if inner and all(y.kind == 'id' or y.text in ('.', '[', ']', '<', '>', ',') for y in inner) and k + 1 < len(t) and (i == 0 or t[i - 1].kind == 'op' and t[i - 1].text not in (')', ']') or t[i - 1].text in ('return', 'case', 'throw')):
                n = t[k + 1]; name = inner[0].text
                if n.text == 'where': continue
                if (name in PRIMITIVES | {'bool', 'string', 'object'} or name[0].isupper() and (n.kind in ('id', 'str', 'num', 'chr') and n.text not in ('is', 'in') or n.text == '(')) and (n.kind in ('id', 'num', 'str', 'chr') or n.text in ('(', '-', '!', '~')): t[k].mark = 'cast'
        if x.text in ('-', '+', '!', '~') and (i == 0 or t[i - 1].kind == 'op' and t[i - 1].text not in (')', ']') and t[i - 1].mark != 'cast' or t[i - 1].mark == 'cast' or t[i - 1].text in ('return', 'case', '=>')): x.mark = 'unary'

    for i, x in enumerate(t):
        n = t[i + 1] if i + 1 < len(t) else None
        if x.kind in ('line', 'block', 'doc'):
            if x.kind != 'doc' and not x.first and lines and not cur: lines[-1] += ' ' + x.text
            elif depth or cur.strip():
                if x.kind == 'line' and cur.strip(): cur += ' /* ' + x.text[2:].strip() + ' */ '
                else: cur += ' ' + x.text + ' '
            else:
                if x.blank and lines and lines[-1].strip() not in ('{', ''): lines.append('')
                text = doc(x.text) if x.kind == 'doc' else x.text.split('\n')
                lines.extend('    ' * pad + l.strip() if l.strip() else '' for l in text); after = False
            continue
        if not cur and depth == 0:
            if (after and x.text not in ('}', 'else', 'catch', 'finally', 'while', ')', ';', ',') or x.blank and lines and lines[-1].strip() not in ('{', '') and not lines[-1].strip().startswith('//')) and lines and lines[-1] != '': lines.append('')
            after = False
        if x.mark == 'arms': stack.append(('arms', depth, pad)); flush(); lines.append('    ' * pad + '{'); pad += 1; depth = 0; previous = x; continue
        if x.text == '{' and x.kind == 'op':
            p = previous.text if previous else ''
            if p in ('=', '{', ',', ']', '(', 'return') and not (p == ']' and False) or stack[-1][0] == 'init':
                nested = stack[-1][0] == 'init' and p in ('{', ',')
                cur += ' new[] ' if p == '=' else 'new[] ' if nested else ''
                cur = cur.rstrip() + ' { '; stack.append(('init', depth, pad)); previous = x; continue
            stack.append(('lambda' if p == '=>' else 'block', depth, pad)); flush(); lines.append('    ' * pad + '{'); pad += 1; depth = 0; previous = x; control = False; continue
        if x.text == '}' and x.kind == 'op':
            kind, depth, before = stack.pop()
            if kind == 'init': cur = cur.rstrip().rstrip(',') + ' }'; previous = x; continue
            flush(); pad = before
            while lines and lines[-1] == '': lines.pop()
            if kind in ('lambda', 'arms'): cur = '}'; previous = x; continue
            lines.append('    ' * pad + '}'); after = True; previous = x; continue
        if x.text == '(' and x.kind == 'op': depth += 1
        elif x.text == ')' and x.kind == 'op': depth -= 1
        if x.text == ':' and depth == 0 and re.match(r'(case .*|default|\w+)$', cur.strip()) and '?' not in cur: x.mark = 'label'
        if x.text == '=' and n is not None and n.text == '{': pass
        cur += space(previous, x) + x.text
        if x.text == ';' and depth == 0 and stack[-1][0] != 'init' or x.text == ',' and depth == 0 and stack[-1][0] == 'arms': flush()
        elif x.mark == 'label': flush()
        elif x.kind == 'raw': flush()
        elif x.text == ')' and depth == 0 and n is not None and n.text not in ('{', ';') and re.match(r'(if|for|foreach|while|using|else if|lock) ?\(', cur.strip()) and n.text not in ('.', '&&', '||', '?', '=', '+', '-') and n.kind != 'op' or x.text == 'else' and n is not None and n.text not in ('{', 'if'):
            keep = cur.strip(); flush(); single = 0 if keep.startswith('using') and n.text == 'using' else 1
        previous = x
    flush()
    return queries(chained(cases(lines)))


def cases(lines):
    """indents what follows a case label"""
    labels = []
    for i, l in enumerate(lines):
        if not l.strip(): continue
        depth, label = (len(l) - len(l.lstrip())) // 4, re.match(r'(case .*|default):( //.*)?$', l.strip())
        while labels and depth < labels[-1]: labels.pop()
        if label and (not labels or labels[-1] != depth): labels.append(depth)
        lines[i] = '    ' * (len(labels) - bool(label)) + l
    return lines


def member(name, base, args, body, captured, types, level):
    parameters = ', '.join(f"{render(k)} {'@' * (n in KEYWORDS)}{n}" for k, n in captured)
    a = ' '.join(show(loops(substitute(args, types, {})), 0)).strip()
    b = ''.join(show(substitute(base, types, {}), 0))
    interface = f'({a})' if a else ''
    types = {**types, **{n: (k, False, k) for k, n in captured if n in ('pclass', 'aclass', 'bclass')}}
    depth, last = 0, ''
    for x in base:
        depth += (x.text == '<') - (x.text == '>')
        if depth == 0 and x.kind == 'id': last = x.text
    inner = translate_tokens(body, types, True, level + 1, 'sealed plain' if last in interfaces else 'sealed', [n for _, n in captured], name)
    return ['', '    ' * level + f'private sealed class {name}({parameters}) : {b}{interface}', '    ' * level + '{'] + inner + ['    ' * level + '}']


def render(java_type):
    tokens = scan(java_type); generics(tokens)
    return ''.join(show(substitute(tokens, {}, {}), 0))


def translate_tokens(t, types, inside, level, kind='class', given=(), owner='Outer'):
    types = {**types, **declared(t)}
    lifted = lift(t, types, [n for n in types if n not in declared(t)] if not given and not inside else given, owner)
    t = modifiers(loops(substitute(t, types, {})), inside, kind)
    lines = show(t, level)
    for name, base, args, body, captured in reversed(lifted):
        at, depth = place(lines, 'new ' + name + '(', level) if inside else (len(lines), level)
        lines[at:at] = member(name, base, args, body, captured, types, depth)
    return lines


def place(lines, text, level):
    """the line after the member that holds a text, and how deep that member is"""
    def deep(l): return (len(l) - len(l.lstrip())) // 4
    use = next((i for i, l in enumerate(lines) if text in l), None)
    if use is None: return len(lines), level
    depth, i = deep(lines[use]), use
    while i > 0:
        i -= 1
        if lines[i].strip() == '{' and deep(lines[i]) < depth:
            depth = deep(lines[i])
            if re.match(r'[^=(]*\b(class|interface|enum|record|struct) \w+', lines[i - 1].strip()): level = depth + 1; break
    end = use
    while end < len(lines) and not (lines[end].strip() and deep(lines[end]) == level and lines[end].rstrip()[-1] in '};'): end += 1
    return min(end + 1, len(lines)), level


def translate(java, inside=True, level=1, names=None, target=''):
    """java: some members of a class, or statements when inside is False. names: extra declarations, {'name': 'JavaType'}.
    target: the text of the C# file it goes to, for the names that are taken there"""
    taken.clear()
    taken.update(re.findall(r'class (Anonymous\w+)', target))
    if re.search(r'(?m)^import java\.util\.Map\.Entry;', java): taken.add('Map.Entry')
    java = re.sub(r'(?m)^(package|import) [^;]*;.*\n', '', re.sub(r'\A/\*\n \* Licensed to.*?\*/\n', '', java, flags=re.S))
    t = scan(java)
    generics(t)
    for i in range(len(t) - 1, 0, -1):
        if t[i].text == '<' and t[i].mark == 'gen' and t[i - 1].text == '.':
            k = close(t, i, '<', '>') + 1
            t[i:k + 1] = [t[k]] + t[i:k]
    boxes(t)
    unchecked(t)
    packages(t)
    wildcards(t)
    closers(t)
    literals(t)
    diamonds(t)
    bounds(t)
    arrays(t)
    resources(t)
    catches(t)
    rethrows(t)
    locks(t)
    switches(t)
    iterators(t)
    formats(t)
    functional(t)
    types = {n: (re.split(r'\W', k)[0], k.endswith('[]'), k) for n, k in (names or {}).items()}
    delegates(t, {**types, **declared(t)})
    text = '\n'.join(translate_tokens(t, types, inside, level)) + '\n'
    text = re.sub(r'\bThreadWrapper (\w+) = Thread\.CurrentThread\(\)', r'Thread \1 = Thread.CurrentThread', text).replace('Thread.CurrentThread()', 'Thread.CurrentThread')
    text = re.sub(r'\bclass (\w+)((?:<[^>\n]*>)?(?:\([^)\n]*\))?) : DocIDMerger\.Sub\b', r'class \1\2 : DocIDMerger<\1>.Sub', text)
    text = text.replace('.Stream().MapToInt(int.IntValue).ToArray()', '.ToArray()')
    return text.replace('Runnable::run', 'WrapperUtils.Create((Runnable r) => r())')


def added(checkout, commit, path):
    whole = subprocess.run(['git', '-C', checkout, 'show', '-M', '--format=', '-U0', commit], capture_output=True, text=True, encoding='utf-8', check=True).stdout
    diff = next(d for d in re.split(r'(?m)^(?=diff --git )', whole) if f'\n+++ b/{path}\n' in d)
    return [''.join(l[1:] + '\n' for l in h.split('\n')[1:] if l.startswith('+')) for h in re.split(r'\n(?=@@ )', diff)[1:]]


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8', newline='\n')
    if len(sys.argv) == 4:
        for hunk in added(*sys.argv[1:]):
            if not hunk.lstrip().startswith('import '): print(translate(hunk))
    elif len(sys.argv) == 2: print(translate(sys.stdin.read() if sys.argv[1] == '-' else open(sys.argv[1], encoding='utf-8').read()))
    else: sys.exit(__doc__)
