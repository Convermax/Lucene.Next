"""Translates Java Snowball stemmers generated for Apache Lucene into C#.

Usage:
  python tools/port/snowball2cs.py <git-repo> <commit> <out-dir>
  python tools/port/snowball2cs.py <java-file-or-dir> <out-dir>
"""
from __future__ import annotations

import os
import re
import subprocess
import sys

JAVA_EXT_DIR = 'lucene/analysis/common/src/java/org/tartarus/snowball/ext'

TOKEN_RE = re.compile(
    r'(?P<ws>[ \t\r\f]+)'
    r'|(?P<nl>\n)'
    r'|(?P<doc>/\*\*.*?\*/)'
    r'|(?P<block>/\*.*?\*/)'
    r'|(?P<line>//[^\n]*)'
    r'|(?P<str>"(?:\\.|[^"\\])*")'
    r'|(?P<chr>\'(?:\\.|[^\'\\])+\')'
    r'|(?P<num>0[xX][0-9a-fA-F_]+[lL]?|\d+[lL]?)'
    r'|(?P<id>[A-Za-z_$][\w$]*)'
    r'|(?P<op>>>>=|<<=|>>=|>>>|::|->|\+\+|--|&&|\|\||[-+*/%&|^!=<>]=|<<|>>|[-+*/%&|^!~=<>?:;,.(){}\[\]@])',
    re.S,
)

CS_KEYWORDS = {
    'abstract', 'as', 'base', 'bool', 'break', 'byte', 'case', 'catch', 'char', 'checked',
    'class', 'const', 'continue', 'decimal', 'default', 'delegate', 'do', 'double', 'else',
    'enum', 'event', 'explicit', 'extern', 'false', 'finally', 'fixed', 'float', 'for',
    'foreach', 'goto', 'if', 'implicit', 'in', 'int', 'interface', 'internal', 'is', 'lock',
    'long', 'namespace', 'new', 'null', 'object', 'operator', 'out', 'override', 'params',
    'private', 'protected', 'public', 'readonly', 'ref', 'return', 'sbyte', 'sealed', 'short',
    'sizeof', 'stackalloc', 'static', 'string', 'struct', 'switch', 'this', 'throw', 'true',
    'try', 'typeof', 'uint', 'ulong', 'unchecked', 'unsafe', 'ushort', 'using', 'virtual',
    'void', 'volatile', 'while',
}

JAVA_KEYWORDS = {
    'abstract', 'break', 'case', 'class', 'continue', 'default', 'else', 'extends', 'final',
    'for', 'if', 'import', 'instanceof', 'int', 'long', 'new', 'package', 'private', 'protected',
    'public', 'return', 'static', 'switch', 'this', 'true', 'false', 'null', 'void', 'while',
    'boolean', 'char',
}

FORBIDDEN_KEYWORDS = {
    'catch', 'do', 'finally', 'synchronized', 'throw', 'throws', 'try', 'enum', 'interface',
    'super', 'native', 'volatile', 'transient', 'assert', 'byte', 'short', 'float', 'double',
    'Object',
}

SUPPORTED_AMONG_ARITIES = {3, 5}


class Token:
    __slots__ = ('kind', 'text', 'line')

    def __init__(self, kind: str, text: str, line: int):
        self.kind = kind
        self.text = text
        self.line = line

    def __repr__(self) -> str:
        return f'Token({self.kind}, {self.text!r}, L{self.line})'


def tokenize(java: str) -> list[Token]:
    tokens: list[Token] = []
    pos = 0
    line = 1
    n = len(java)
    while pos < n:
        m = TOKEN_RE.match(java, pos)
        if not m:
            raise ValueError(f'Line {line}: unexpected text: {java[pos:pos + 40]!r}')
        kind = m.lastgroup
        text = m.group()
        if kind == 'nl':
            line += 1
        elif kind != 'ws':
            tokens.append(Token(kind, text, line))
            if kind in ('doc', 'block'):
                line += text.count('\n')
        pos = m.end()
    return tokens


def find_matching(tokens: list[Token], start: int, open_tok: str, close_tok: str) -> int:
    depth = 0
    for i in range(start, len(tokens)):
        t = tokens[i]
        if t.kind == 'op':
            if t.text == open_tok:
                depth += 1
            elif t.text == close_tok:
                depth -= 1
                if depth == 0:
                    return i
    raise ValueError(f'Line {tokens[start].line}: unmatched {open_tok!r}')


def split_top_level_commas(tokens: list[Token]) -> list[list[Token]]:
    parts: list[list[Token]] = []
    cur: list[Token] = []
    p_depth = b_depth = k_depth = 0
    for t in tokens:
        if t.kind == 'op':
            if t.text == '(':
                p_depth += 1
            elif t.text == ')':
                p_depth -= 1
            elif t.text == '[':
                b_depth += 1
            elif t.text == ']':
                b_depth -= 1
            elif t.text == '{':
                k_depth += 1
            elif t.text == '}':
                k_depth -= 1
            elif t.text == ',' and p_depth == 0 and b_depth == 0 and k_depth == 0:
                parts.append(cur)
                cur = []
                continue
        cur.append(t)
    if cur or parts:
        parts.append(cur)
    return parts


def strip_comments(tokens: list[Token]) -> list[Token]:
    return [t for t in tokens if t.kind not in ('doc', 'block', 'line')]


def validate_identifier(tok: Token, context: str) -> None:
    if tok.kind != 'id':
        raise ValueError(f'Line {tok.line}: expected identifier for {context}, got {tok.text!r}')
    if tok.text in CS_KEYWORDS and tok.text not in JAVA_KEYWORDS:
        raise ValueError(f'Line {tok.line}: identifier {tok.text!r} collides with C# keyword')


def check_unsupported_tokens(tokens: list[Token], class_name: str) -> None:
    for i, t in enumerate(tokens):
        if t.kind == 'op' and t.text in ('>>>', '>>>=', '->', '::'):
            raise ValueError(f'{class_name} line {t.line}: unsupported operator {t.text!r}')
        if t.kind == 'id':
            if t.text in FORBIDDEN_KEYWORDS:
                # Allow Object only in `public boolean equals(Object o)`.
                if t.text == 'Object' and i >= 2 and tokens[i - 1].text == '(' and tokens[i - 2].text == 'equals':
                    continue
                raise ValueError(f'{class_name} line {t.line}: unsupported keyword {t.text!r}')
            if t.text in CS_KEYWORDS and t.text not in JAVA_KEYWORDS:
                raise ValueError(f'{class_name} line {t.line}: identifier {t.text!r} collides with C# keyword')


class Translator:
    def __init__(self, java_src: str, filename: str):
        self.java_src = java_src.replace('\r\n', '\n')
        self.filename = filename
        self.tokens = tokenize(self.java_src)
        self.header_comment = self._extract_header_comment()
        self.class_name = ''
        self.label_counter = 0

    def _extract_header_comment(self) -> str:
        for line in self.java_src.splitlines():
            s = line.strip()
            if s.startswith('// Generated from '):
                return s
            if s.startswith('package '):
                break
        return ''

    def translate(self) -> str:
        toks = strip_comments(self.tokens)
        i = 0
        # package org.tartarus.snowball.ext;
        if i + 1 >= len(toks) or toks[i].text != 'package':
            raise ValueError(f'{self.filename}: missing package declaration')
        semi = self._find_semi(toks, i)
        pkg = ''.join(t.text for t in toks[i + 1:semi])
        if pkg != 'org.tartarus.snowball.ext':
            raise ValueError(f'{self.filename}: unexpected package {pkg!r}')
        i = semi + 1

        # skip imports
        while i < len(toks) and toks[i].text == 'import':
            i = self._find_semi(toks, i) + 1

        # class annotations (@SuppressWarnings("unused"))
        while i < len(toks) and toks[i].text == '@':
            i = self._skip_annotation(toks, i)

        # public class <Name> extends org.tartarus.snowball.SnowballStemmer {
        if i + 4 >= len(toks) or toks[i].text != 'public' or toks[i + 1].text != 'class':
            raise ValueError(f'{self.filename}: expected public class declaration at line {toks[i].line}')
        self.class_name = toks[i + 2].text
        validate_identifier(toks[i + 2], 'class name')
        if toks[i + 3].text != 'extends':
            raise ValueError(f'{self.filename}: expected extends clause for {self.class_name}')
        brace_open = i + 4
        while brace_open < len(toks) and toks[brace_open].text != '{':
            brace_open += 1
        base = ''.join(t.text for t in toks[i + 4:brace_open])
        if base != 'org.tartarus.snowball.SnowballStemmer':
            raise ValueError(f'{self.filename}: unexpected base class {base!r}')
        brace_close = find_matching(toks, brace_open, '{', '}')
        if brace_close != len(toks) - 1:
            raise ValueError(f'{self.filename}: unexpected tokens after class body at line {toks[brace_close + 1].line}')

        body = toks[brace_open + 1:brace_close]
        check_unsupported_tokens(body, self.class_name)
        members = self._translate_class_body(body)

        lines: list[str] = []
        if self.header_comment:
            lines.append(self.header_comment)
        lines.append('// Translated to C# by tools/port/snowball2cs.py.')
        lines.append('')
        lines.append('namespace Snowball;')
        lines.append('')
        lines.append(f'public class {self.class_name} : SnowballStemmer')
        lines.append('{')
        lines.extend(members)
        lines.append('}')
        return '\n'.join(lines) + '\n'

    def _find_semi(self, toks: list[Token], start: int) -> int:
        for i in range(start, len(toks)):
            if toks[i].kind == 'op' and toks[i].text == ';':
                return i
        raise ValueError(f'{self.filename} line {toks[start].line}: missing semicolon')

    def _skip_annotation(self, toks: list[Token], start: int) -> int:
        i = start + 1
        if i >= len(toks) or toks[i].kind != 'id':
            raise ValueError(f'{self.filename} line {toks[start].line}: invalid annotation')
        i += 1
        if i < len(toks) and toks[i].text == '(':
            i = find_matching(toks, i, '(', ')') + 1
        return i

    def _translate_class_body(self, body: list[Token]) -> list[str]:
        out: list[str] = []
        i = 0
        n = len(body)
        while i < n:
            has_override = False
            while i < n and body[i].text == '@':
                ann_name = body[i + 1].text if i + 1 < n else ''
                if ann_name == 'Override':
                    has_override = True
                elif ann_name != 'SuppressWarnings':
                    raise ValueError(f'{self.class_name} line {body[i].line}: unsupported annotation @{ann_name}')
                i = self._skip_annotation(body, i)

            mod_start = i
            mods: list[str] = []
            while i < n and body[i].text in ('public', 'protected', 'private', 'static', 'final'):
                mods.append(body[i].text)
                i += 1
            if not mods:
                raise ValueError(f'{self.class_name} line {body[i].line}: unexpected member starting with {body[i].text!r}')
            if 'class' in [body[i].text] if i < n else False:
                raise ValueError(f'{self.class_name} line {body[i].line}: nested classes are not supported')

            # Parse type (possibly qualified like java.lang.invoke.MethodHandles.Lookup, optionally [])
            type_start = i
            if i >= n or body[i].kind != 'id':
                raise ValueError(f'{self.class_name} line {body[i].line}: expected type name')
            i += 1
            while i + 1 < n and body[i].text == '.' and body[i + 1].kind == 'id':
                i += 2
            type_name = ''.join(t.text for t in body[type_start:i])
            if i + 1 < n and body[i].text == '[' and body[i + 1].text == ']':
                type_name += '[]'
                i += 2
            if i >= n:
                raise ValueError(f'{self.class_name} line {body[mod_start].line}: truncated member declaration')
            if body[i].text == '<':
                raise ValueError(f'{self.class_name} line {body[i].line}: generics are not supported')

            name_tok = body[i]
            validate_identifier(name_tok, 'member name')
            name = name_tok.text
            i += 1

            if i < n and body[i].text == '(':
                # Method
                params_end = find_matching(body, i, '(', ')')
                params = body[i + 1:params_end]
                i = params_end + 1
                if i >= n or body[i].text != '{':
                    raise ValueError(f'{self.class_name} line {name_tok.line}: expected method body for {name}')
                m_end = find_matching(body, i, '{', '}')
                m_body = body[i + 1:m_end]
                i = m_end + 1
                if out:
                    out.append('')
                out.extend(self._translate_method(mods, has_override, type_name, name, params, m_body))
            else:
                # Field
                semi = self._find_semi(body, i)
                init_toks: list[Token] = []
                if i < semi:
                    if body[i].text != '=':
                        raise ValueError(f'{self.class_name} line {body[i].line}: expected = or ; in field {name}')
                    init_toks = body[i + 1:semi]
                i = semi + 1
                field_lines = self._translate_field(mods, type_name, name, init_toks)
                if field_lines:
                    if out and (type_name in ('Among[]', 'char[]') and 'static' in mods):
                        out.append('')
                    out.extend(field_lines)
        return out

    def _translate_field(self, mods: list[str], type_name: str, name: str, init_toks: list[Token]) -> list[str]:
        if type_name == 'java.lang.invoke.MethodHandles.Lookup' or name == 'serialVersionUID':
            return []
        if type_name not in ('Among[]', 'char[]', 'int', 'boolean'):
            raise ValueError(f'{self.class_name}: unsupported field type {type_name!r} for {name}')
        cs_mods = ['readonly' if m == 'final' else m for m in mods]
        cs_type = 'bool' if type_name == 'boolean' else type_name
        if type_name == 'Among[]':
            return self._translate_among_array(cs_mods, name, init_toks)
        if type_name == 'char[]' and 'static' in mods:
            if not init_toks or init_toks[0].text != '{' or init_toks[-1].text != '}':
                raise ValueError(f'{self.class_name}: expected array initializer for {name}')
            items = []
            for t in init_toks[1:-1]:
                if t.text == ',':
                    continue
                if t.kind != 'num':
                    raise ValueError(f'{self.class_name} line {t.line}: expected numeric literal in char[] {name}, got {t.text!r}')
                val = int(t.text, 0)
                if not (0 <= val <= 0xFFFF):
                    raise ValueError(f'{self.class_name} line {t.line}: char[] value out of range: {val}')
                items.append(f'(char){t.text}')
            vals = ', '.join(items)
            if len(vals) <= 92:
                return [f'    {" ".join(cs_mods)} {cs_type} {name} = {{ {vals} }};']
            lines = [f'    {" ".join(cs_mods)} {cs_type} {name} =', '    {']
            for idx in range(0, len(items), 12):
                chunk = ', '.join(items[idx:idx + 12])
                suffix = ',' if idx + 12 < len(items) else ''
                lines.append(f'        {chunk}{suffix}')
            lines.append('    };')
            return lines
        if not init_toks:
            return [f'    {" ".join(cs_mods)} {cs_type} {name};']
        expr = self._translate_expr(init_toks)
        return [f'    {" ".join(cs_mods)} {cs_type} {name} = {expr};']

    def _translate_among_array(self, cs_mods: list[str], name: str, init_toks: list[Token]) -> list[str]:
        if not init_toks or init_toks[0].text != '{' or init_toks[-1].text != '}':
            raise ValueError(f'{self.class_name}: expected Among[] initializer for {name}')
        elements = split_top_level_commas(init_toks[1:-1])
        lines = [f'    {" ".join(cs_mods)} Among[] {name} =', '    {']
        for idx, elem in enumerate(elements):
            if not elem:
                continue
            if len(elem) < 5 or elem[0].text != 'new' or elem[1].text != 'Among' or elem[2].text != '(' or elem[-1].text != ')':
                raise ValueError(f'{self.class_name}: unexpected Among element in {name}: {elem!r}')
            args = split_top_level_commas(elem[3:-1])
            if len(args) not in SUPPORTED_AMONG_ARITIES:
                raise ValueError(f'{self.class_name}: unsupported Among arity {len(args)} in {name}')
            s_arg = self._translate_expr(args[0])
            sub_arg = self._translate_expr(args[1])
            res_arg = self._translate_expr(args[2])
            if len(args) == 3:
                entry = f'new Among({s_arg}, {sub_arg}, {res_arg})'
            else:
                if len(args[3]) != 1 or args[3][0].kind != 'str':
                    raise ValueError(f'{self.class_name}: expected string method name in Among in {name}')
                if len(args[4]) != 1 or args[4][0].text != 'methodObject':
                    raise ValueError(f'{self.class_name}: expected methodObject in Among in {name}')
                method_name = args[3][0].text[1:-1]
                entry = f'new Among({s_arg}, {sub_arg}, {res_arg}, static s => (({self.class_name})s).{method_name}())'
            comma = ',' if idx < len(elements) - 1 and elements[idx + 1] else ''
            lines.append(f'        {entry}{comma}')
        lines.append('    };')
        return lines

    def _translate_method(
        self,
        mods: list[str],
        has_override: bool,
        type_name: str,
        name: str,
        params: list[Token],
        body: list[Token],
    ) -> list[str]:
        if name == 'stem' and not params and type_name == 'boolean' and has_override:
            sig = '    public override bool Stem()'
        elif name == 'equals' and len(params) == 2 and params[0].text == 'Object' and type_name == 'boolean' and has_override:
            pname = params[1].text
            if [t.text for t in body] != ['return', pname, 'instanceof', self.class_name, ';']:
                raise ValueError(f'{self.class_name}: unexpected equals() body: {body!r}')
            return [
                f'    public override bool Equals(object? {pname})',
                '    {',
                f'        return {pname} is {self.class_name};',
                '    }',
            ]
        elif name == 'hashCode' and not params and type_name == 'int' and has_override:
            expected = ['return', self.class_name, '.', 'class', '.', 'getName', '(', ')', '.', 'hashCode', '(', ')', ';']
            if [t.text for t in body] != expected:
                raise ValueError(f'{self.class_name}: unexpected hashCode() body: {body!r}')
            return [
                '    public override int GetHashCode()',
                '    {',
                f'        return typeof({self.class_name}).FullName!.GetHashCode();',
                '    }',
            ]
        else:
            if has_override:
                raise ValueError(f'{self.class_name}: unexpected @Override method {name}')
            if params:
                raise ValueError(f'{self.class_name}: unexpected parameters on method {name}: {params!r}')
            if type_name not in ('boolean', 'int'):
                raise ValueError(f'{self.class_name}: unsupported return type {type_name!r} on {name}')
            cs_type = 'bool' if type_name == 'boolean' else type_name
            sig = f'    {" ".join(mods)} {cs_type} {name}()'

        self.label_counter = 0
        label_stack: list[dict] = []
        lines = [sig, '    {']
        lines.extend(self._translate_stmt_list(body, 2, label_stack))
        lines.append('    }')
        return lines

    def _translate_stmt_list(self, toks: list[Token], indent: int, label_stack: list[dict]) -> list[str]:
        out: list[str] = []
        i = 0
        n = len(toks)
        pad = '    ' * indent
        while i < n:
            t = toks[i]
            # Labeled statement: <label>: { ... } | <label>: while (...) { ... } | <label>: for (...) { ... }
            if t.kind == 'id' and i + 1 < n and toks[i + 1].text == ':':
                j_label = t.text
                if j_label == 'default':
                    raise ValueError(f'{self.class_name} line {t.line}: unexpected default: outside switch')
                cs_label = f'{j_label}_{self.label_counter}'
                self.label_counter += 1
                entry = {'java': j_label, 'cs': cs_label, 'used': False}
                i += 2
                if i >= n:
                    raise ValueError(f'{self.class_name} line {t.line}: dangling label {j_label}')
                label_stack.append(entry)
                if toks[i].text == '{':
                    end = find_matching(toks, i, '{', '}')
                    out.append(f'{pad}{{')
                    out.extend(self._translate_stmt_list(toks[i + 1:end], indent + 1, label_stack))
                    out.append(f'{pad}}}')
                    i = end + 1
                elif toks[i].text in ('while', 'for'):
                    stmt_lines, i = self._translate_control_block(toks, i, indent, label_stack)
                    out.extend(stmt_lines)
                else:
                    raise ValueError(f'{self.class_name} line {toks[i].line}: unsupported target {toks[i].text!r} for label {j_label}')
                label_stack.pop()
                if entry['used']:
                    out.append(f'{pad}{cs_label}: ;')
                continue

            if t.text == '{':
                end = find_matching(toks, i, '{', '}')
                out.append(f'{pad}{{')
                out.extend(self._translate_stmt_list(toks[i + 1:end], indent + 1, label_stack))
                out.append(f'{pad}}}')
                i = end + 1
                continue

            if t.text == 'if':
                cond_end = find_matching(toks, i + 1, '(', ')')
                cond = self._translate_expr(toks[i + 2:cond_end])
                if cond_end + 1 >= n or toks[cond_end + 1].text != '{':
                    raise ValueError(f'{self.class_name} line {t.line}: expected {{ after if (...)')
                body_end = find_matching(toks, cond_end + 1, '{', '}')
                out.append(f'{pad}if ({cond})')
                out.append(f'{pad}{{')
                out.extend(self._translate_stmt_list(toks[cond_end + 2:body_end], indent + 1, label_stack))
                out.append(f'{pad}}}')
                i = body_end + 1
                while i < n and toks[i].text == 'else':
                    i += 1
                    if i < n and toks[i].text == 'if':
                        c2_end = find_matching(toks, i + 1, '(', ')')
                        c2 = self._translate_expr(toks[i + 2:c2_end])
                        if c2_end + 1 >= n or toks[c2_end + 1].text != '{':
                            raise ValueError(f'{self.class_name} line {toks[i].line}: expected {{ after else if (...)')
                        b2_end = find_matching(toks, c2_end + 1, '{', '}')
                        out.append(f'{pad}else if ({c2})')
                        out.append(f'{pad}{{')
                        out.extend(self._translate_stmt_list(toks[c2_end + 2:b2_end], indent + 1, label_stack))
                        out.append(f'{pad}}}')
                        i = b2_end + 1
                    elif i < n and toks[i].text == '{':
                        b2_end = find_matching(toks, i, '{', '}')
                        out.append(f'{pad}else')
                        out.append(f'{pad}{{')
                        out.extend(self._translate_stmt_list(toks[i + 1:b2_end], indent + 1, label_stack))
                        out.append(f'{pad}}}')
                        i = b2_end + 1
                    else:
                        raise ValueError(f'{self.class_name} line {toks[i].line}: expected {{ or if after else')
                continue

            if t.text in ('while', 'for'):
                stmt_lines, i = self._translate_control_block(toks, i, indent, label_stack)
                out.extend(stmt_lines)
                continue

            if t.text == 'switch':
                cond_end = find_matching(toks, i + 1, '(', ')')
                cond = self._translate_expr(toks[i + 2:cond_end])
                if cond_end + 1 >= n or toks[cond_end + 1].text != '{':
                    raise ValueError(f'{self.class_name} line {t.line}: expected {{ after switch (...)')
                body_end = find_matching(toks, cond_end + 1, '{', '}')
                out.append(f'{pad}switch ({cond})')
                out.append(f'{pad}{{')
                out.extend(self._translate_switch_body(toks[cond_end + 2:body_end], indent + 1, label_stack))
                out.append(f'{pad}}}')
                i = body_end + 1
                continue

            if t.text == 'break':
                if i + 1 < n and toks[i + 1].text == ';':
                    out.append(f'{pad}break;')
                    i += 2
                    continue
                if i + 2 < n and toks[i + 1].kind == 'id' and toks[i + 2].text == ';':
                    target = toks[i + 1].text
                    cs_target = self._resolve_label(label_stack, target, t.line)
                    out.append(f'{pad}goto {cs_target};')
                    i += 3
                    continue
                raise ValueError(f'{self.class_name} line {t.line}: unsupported break syntax')

            if t.text == 'continue':
                if i + 1 < n and toks[i + 1].text == ';':
                    out.append(f'{pad}continue;')
                    i += 2
                    continue
                raise ValueError(f'{self.class_name} line {t.line}: labeled continue is not supported')

            if t.text == 'return':
                semi = self._find_semi(toks, i)
                if semi == i + 1:
                    out.append(f'{pad}return;')
                else:
                    expr = self._translate_expr(toks[i + 1:semi])
                    out.append(f'{pad}return {expr};')
                i = semi + 1
                continue

            # Simple statement (declaration, assignment, call)
            semi = self._find_semi(toks, i)
            stmt = self._translate_simple_stmt(toks[i:semi])
            out.append(f'{pad}{stmt};')
            i = semi + 1
        return out

    def _translate_control_block(self, toks: list[Token], i: int, indent: int, label_stack: list[dict]) -> tuple[list[str], int]:
        pad = '    ' * indent
        kw = toks[i].text
        cond_end = find_matching(toks, i + 1, '(', ')')
        header = self._translate_expr(toks[i + 2:cond_end])
        if cond_end + 1 >= len(toks) or toks[cond_end + 1].text != '{':
            raise ValueError(f'{self.class_name} line {toks[i].line}: expected {{ after {kw} (...)')
        body_end = find_matching(toks, cond_end + 1, '{', '}')
        lines = [f'{pad}{kw} ({header})', f'{pad}{{']
        lines.extend(self._translate_stmt_list(toks[cond_end + 2:body_end], indent + 1, label_stack))
        lines.append(f'{pad}}}')
        return lines, body_end + 1

    def _translate_switch_body(self, toks: list[Token], indent: int, label_stack: list[dict]) -> list[str]:
        out: list[str] = []
        pad = '    ' * indent
        i = 0
        n = len(toks)
        while i < n:
            if toks[i].text not in ('case', 'default'):
                raise ValueError(f'{self.class_name} line {toks[i].line}: expected case/default inside switch')
            while i < n and toks[i].text in ('case', 'default'):
                if toks[i].text == 'case':
                    colon = i + 1
                    while colon < n and toks[colon].text != ':':
                        colon += 1
                    label_expr = self._translate_expr(toks[i + 1:colon])
                    out.append(f'{pad}case {label_expr}:')
                    i = colon + 1
                else:
                    if i + 1 >= n or toks[i + 1].text != ':':
                        raise ValueError(f'{self.class_name} line {toks[i].line}: malformed default:')
                    out.append(f'{pad}default:')
                    i += 2
            # Collect statements until next top-level case/default
            stmt_start = i
            depth = 0
            while i < n:
                if toks[i].kind == 'op':
                    if toks[i].text == '{':
                        depth += 1
                    elif toks[i].text == '}':
                        depth -= 1
                if depth == 0 and toks[i].text in ('case', 'default'):
                    break
                i += 1
            stmt_toks = toks[stmt_start:i]
            if not stmt_toks:
                continue
            translated = self._translate_stmt_list(stmt_toks, indent + 1, label_stack)
            if not translated:
                raise ValueError(f'{self.class_name}: empty switch case body')
            last = translated[-1].strip()
            if not (last == 'break;' or last.startswith('return ') or last == 'return;' or last.startswith('goto ')):
                raise ValueError(f'{self.class_name} line {stmt_toks[-1].line}: unsupported switch fallthrough ending with {last!r}')
            out.extend(translated)
        return out

    def _resolve_label(self, label_stack: list[dict], java_label: str, line: int) -> str:
        for entry in reversed(label_stack):
            if entry['java'] == java_label:
                entry['used'] = True
                return entry['cs']
        raise ValueError(f'{self.class_name} line {line}: unresolved label {java_label!r}')

    def _translate_simple_stmt(self, toks: list[Token]) -> str:
        # Handle System.arraycopy(a, b, c, d, e)
        if (
            len(toks) >= 5
            and toks[0].text == 'System'
            and toks[1].text == '.'
            and toks[2].text == 'arraycopy'
            and toks[3].text == '('
            and toks[-1].text == ')'
        ):
            args = split_top_level_commas(toks[4:-1])
            if len(args) != 5:
                raise ValueError(f'{self.class_name} line {toks[0].line}: System.arraycopy expected 5 args')
            return 'Array.Copy(' + ', '.join(self._translate_expr(a) for a in args) + ')'
        return self._translate_expr(toks)

    def _translate_expr(self, toks: list[Token]) -> str:
        out: list[str] = []
        i = 0
        n = len(toks)
        while i < n:
            t = toks[i]
            # Arrays.copyOfRange(arr, from, to) -> arr[from..to]
            if (
                t.text == 'Arrays'
                and i + 3 < n
                and toks[i + 1].text == '.'
                and toks[i + 2].text == 'copyOfRange'
                and toks[i + 3].text == '('
            ):
                end = find_matching(toks, i + 3, '(', ')')
                args = split_top_level_commas(toks[i + 4:end])
                if len(args) != 3:
                    raise ValueError(f'{self.class_name} line {t.line}: Arrays.copyOfRange expected 3 args')
                arr_s = self._translate_expr(args[0])
                from_s = self._translate_expr(args[1])
                to_s = self._translate_expr(args[2])
                out.append(f'{arr_s}[{from_s}..{to_s}]')
                i = end + 1
                continue

            # new CharArraySequence(arr, len) -> new ReadOnlySpan<char>(arr, 0, len)
            if (
                t.text == 'new'
                and i + 2 < n
                and toks[i + 1].text == 'CharArraySequence'
                and toks[i + 2].text == '('
            ):
                end = find_matching(toks, i + 2, '(', ')')
                args = split_top_level_commas(toks[i + 3:end])
                if len(args) != 2:
                    raise ValueError(f'{self.class_name} line {t.line}: CharArraySequence expected 2 args')
                arr_s = self._translate_expr(args[0])
                len_s = self._translate_expr(args[1])
                out.append(f'new ReadOnlySpan<char>({arr_s}, 0, {len_s})')
                i = end + 1
                continue

            # .length -> .Length
            if t.text == '.' and i + 1 < n and toks[i + 1].text == 'length':
                out.append('.Length')
                i += 2
                continue

            if t.text == 'boolean':
                out.append('bool')
                i += 1
                continue

            # Recursively handle (...) to apply expression rewrites inside
            if t.kind == 'op' and t.text == '(':
                end = find_matching(toks, i, '(', ')')
                inner = self._translate_expr(toks[i + 1:end])
                out.append(f'({inner})')
                i = end + 1
                continue

            if t.kind == 'op' and t.text == '[':
                end = find_matching(toks, i, '[', ']')
                inner = self._translate_expr(toks[i + 1:end])
                out.append(f'[{inner}]')
                i = end + 1
                continue

            out.append(t.text)
            i += 1

        return self._join_tokens(out)

    @staticmethod
    def _join_tokens(parts: list[str]) -> str:
        if not parts:
            return ''
        res = [parts[0]]
        for idx in range(1, len(parts)):
            prev_prev = parts[idx - 2] if idx >= 2 else ''
            prev = parts[idx - 1]
            cur = parts[idx]
            if _need_space(prev_prev, prev, cur):
                res.append(' ')
            res.append(cur)
        return ''.join(res)


def _need_space(prev_prev: str, prev: str, cur: str) -> bool:
    if prev in ('(', '[', '.', '!', '++', '--') or cur in (')', ']', '.', ',', ';', '++', '--'):
        return False
    if prev == '-' and (not prev_prev or prev_prev in (',', '=', '+=', '-=', '==', '!=', '<', '>', '<=', '>=', 'return', '&&', '||', '(', '[')):
        return False
    if cur.startswith('(') and prev not in ('if', 'while', 'for', 'switch', 'return', '&&', '||', '==', '!=', '<', '>', '<=', '>=', '=', '+=', '-=', '+', '-', '*', '/', '%'):
        return False
    if cur.startswith('[') and prev not in ('=', 'return', '&&', '||', '==', '!=', '<', '>', '<=', '>='):
        return False
    if cur.startswith('.'):
        return False
    return True


def write_stemmer(java_src: str, filename: str, out_dir: str) -> str:
    cs_src = Translator(java_src, filename).translate()
    cs_name = os.path.splitext(os.path.basename(filename))[0] + '.cs'
    out_path = os.path.join(out_dir, cs_name)
    os.makedirs(out_dir, exist_ok=True)
    with open(out_path, 'w', encoding='utf-8', newline='\n') as f:
        f.write(cs_src)
    return cs_name


def run_git(repo: str, commit: str, out_dir: str) -> None:
    listed = subprocess.check_output(
        ['git', '-C', repo, 'ls-tree', '--name-only', commit, JAVA_EXT_DIR + '/'],
        text=True,
        encoding='utf-8',
    ).splitlines()
    java_files = sorted(f for f in listed if f.endswith('Stemmer.java'))
    if not java_files:
        raise SystemExit(f'No *Stemmer.java files found at {commit} in {JAVA_EXT_DIR}')

    written: set[str] = set()
    for jf in java_files:
        src = subprocess.check_output(['git', '-C', repo, 'show', f'{commit}:{jf}'], text=True, encoding='utf-8')
        written.add(write_stemmer(src, jf, out_dir))

    for existing in os.listdir(out_dir):
        if existing.endswith('Stemmer.cs') and existing not in written:
            os.remove(os.path.join(out_dir, existing))

    print(f'Translated {len(written)} stemmers from {commit} to {out_dir}')


def run_path(target: str, out_dir: str) -> None:
    if os.path.isfile(target):
        with open(target, encoding='utf-8') as f:
            name = write_stemmer(f.read(), target, out_dir)
        print(f'Translated {name} to {out_dir}')
        return
    if os.path.isdir(target):
        java_files = sorted(f for f in os.listdir(target) if f.endswith('Stemmer.java'))
        if not java_files:
            raise SystemExit(f'No *Stemmer.java files found in {target}')
        for jf in java_files:
            with open(os.path.join(target, jf), encoding='utf-8') as f:
                write_stemmer(f.read(), jf, out_dir)
        print(f'Translated {len(java_files)} stemmers from {target} to {out_dir}')
        return
    raise SystemExit(f'Path not found: {target}')


def main(argv: list[str]) -> int:
    if len(argv) == 4:
        run_git(argv[1], argv[2], argv[3])
        return 0
    if len(argv) == 3:
        run_path(argv[1], argv[2])
        return 0
    print(__doc__, file=sys.stderr)
    return 2


if __name__ == '__main__':
    raise SystemExit(main(sys.argv))
