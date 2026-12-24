"""Follows Java Lucene: what is new on the line we mirror, on main, and among the open issues and pull requests, against what we
decided about each. docs/port/upstream.md says what to do with it.

usage, from the root of a checkout of the port:
  python tools/port/upstream.py fetch                               the open issues, the open pull requests with their code, both Java lines: a minute
  python tools/port/upstream.py news                                what the next round has to do; writes the verdicts that need nobody
  python tools/port/upstream.py show <id>...                        all there is about an item, to judge it
  python tools/port/upstream.py note <id> <what> <verdict> <note>   writes a verdict into docs/port/upstream.tsv
  python tools/port/upstream.py note <file>                         the same for many: these four on a line each, with tabs between them
  python tools/port/upstream.py range <number>                      the commits of a pull request, as apply-java.py wants them

An id is the number of an issue or a pull request of apache/lucene, or net-<number> for one of apache/lucenenet.
"""
import collections
import concurrent.futures
import datetime
import json
import pathlib
import re
import subprocess
import sys
import time

JAVA = '../lucene'  # only saves downloading its history again
LINE, NEXT = 'branch_11x', 'main'
MODULES = {
    'core': 'Lucene', 'codecs': 'Lucene.Codecs', 'misc': 'Lucene.Misc', 'queries': 'Lucene.Queries',
    'queryparser': 'Lucene.QueryParser', 'analysis/common': 'Lucene.Analysis', 'test-framework': 'Lucene.TestFramework',
}
WHAT = ('bug', 'speed', 'memory', 'feature', 'api', 'format', 'cleanup', 'test', 'docs', 'build', 'other')
VERDICTS = ('take', 'taken', 'wait', 'have', 'no', 'merged')
COLUMNS = ('id', 'kind', 'what', 'verdict', 'reviewed', 'version', 'note', 'title')
FOLLOWED = ('take', 'taken', 'wait')  # the verdicts that a change on Java's side can overturn
TABLE, LEDGER, MARK = pathlib.Path('docs/port/upstream.tsv'), pathlib.Path('docs/port/delta.tsv'), 'Ahead of Java: #'


def run(*command, check=True):
    done = subprocess.run(command, capture_output=True, encoding='utf-8', errors='replace')
    if check and done.returncode: sys.exit(f'{" ".join(command)[:200]}\n{done.stderr[:1000]}')
    return done.stdout


DATA = pathlib.Path(run('git', 'rev-parse', '--path-format=absolute', '--git-common-dir').strip()).parent / '.tmp/port/upstream'
CLONE = DATA / 'lucene.git'


def java(*arguments, check=True): return run('git', '-C', str(CLONE), *arguments, check=check)


# ---- the table

def rows():
    if not TABLE.exists(): return {}
    lines = TABLE.read_text(encoding='utf-8').splitlines()[1:]
    return {row['id']: row for row in (dict(zip(COLUMNS, line.split('\t'))) for line in lines)}


def save(table):
    order = lambda id: (id.startswith('net-'), int(re.sub(r'\D', '', id)))
    lines = ['\t'.join(COLUMNS), *('\t'.join(re.sub(r'\s+', ' ', table[id].get(c) or '').strip() for c in COLUMNS) for id in sorted(table, key=order))]
    TABLE.write_text('\n'.join(lines) + '\n', encoding='utf-8', newline='\n')


def write(table, id, what, verdict, note, known):
    if what not in WHAT: sys.exit(f'{id}: {what!r} is none of {", ".join(WHAT)}')
    if verdict not in VERDICTS: sys.exit(f'{id}: {verdict!r} is none of {", ".join(VERDICTS)}')
    item = known.get(id) or table.get(id) or sys.exit(f'{id} is neither open nor in the table')
    table[id] = {'id': id, 'kind': item['kind'], 'what': what, 'verdict': verdict, 'reviewed': str(datetime.date.today()), 'version': item['version'], 'note': note, 'title': item['title']}


# ---- what GitHub knows

TALK = 'comments(last:%d){totalCount nodes{author{login} createdAt body}}'
ISSUE = 'number title body createdAt updatedAt author{login} labels(first:30){nodes{name}} ' + TALK % 12 + ' closedByPullRequestsReferences(first:5,includeClosedPrs:true){nodes{number state}}'
PULL = 'number title body createdAt updatedAt isDraft baseRefName headRefOid reviewDecision author{login} labels(first:20){nodes{name}} files(first:100){nodes{path additions deletions}} ' + TALK % 12 + ' reviews(last:12){totalCount nodes{author{login} state createdAt body}} closingIssuesReferences(first:10){nodes{number}}'
STATE = '...on PullRequest{state closedAt mergeCommit{oid} baseRefName} ...on Issue{state stateReason closedAt closedByPullRequestsReferences(first:5,includeClosedPrs:true){nodes{number state}}}'


def ask(query, **variables):
    for attempt in range(6):
        more = [x for name, value in variables.items() if value for x in ('-f', f'{name}={value}')]
        done = subprocess.run(['gh', 'api', 'graphql', '-f', f'query={query}', *more], capture_output=True, encoding='utf-8')
        if done.returncode == 0: return json.loads(done.stdout)['data']
        time.sleep(3 * (attempt + 1))
    sys.exit(done.stderr[:500])


def pages(project, kind, size, fields, direction, count):
    items, cursor = [], None
    while len(items) < count:
        found = ask('query($cursor:String){repository(owner:"apache",name:"%s"){%s(states:OPEN,first:%d,after:$cursor,orderBy:{field:CREATED_AT,direction:%s}){pageInfo{hasNextPage endCursor} nodes{%s}}}}' % (project, kind, size, direction, fields), cursor=cursor)['repository'][kind]
        items += found['nodes']; cursor = found['pageInfo']['endCursor']
        if not found['pageInfo']['hasNextPage']: break
    return items


def fetch():
    DATA.mkdir(parents=True, exist_ok=True)
    if not CLONE.exists():
        run('git', 'clone', '-q', '--bare', '--shared', '--no-tags', JAVA, str(CLONE)); java('remote', 'add', 'github', 'https://github.com/apache/lucene.git')
    counts = ask('{' + ' '.join(f'{p}:repository(owner:"apache",name:"{p}"){{issues(states:OPEN){{totalCount}} pullRequests(states:OPEN){{totalCount}}}}' for p in ('lucene', 'lucenenet')) + '}')
    found = {}
    with concurrent.futures.ThreadPoolExecutor(8) as pool:
        jobs = []
        for project, prefix in (('lucene', ''), ('lucenenet', 'net-')):
            for kind, name, size, fields in (('issue', 'issues', 50, ISSUE), ('pull', 'pullRequests', 25, PULL)):
                half = counts[project][name]['totalCount'] // 2 + 1  # from both ends at the same time
                jobs += [(prefix, kind, pool.submit(pages, project, name, size, fields, direction, half)) for direction in ('ASC', 'DESC')]
        for prefix, kind, job in jobs:
            for item in job.result():
                item['kind'] = kind; item['version'] = item['headRefOid'][:8] if kind == 'pull' else f"{item['comments']['totalCount']} comments"
                found[prefix + str(item['number'])] = item
    print(f'{len(found)} open:', dict(collections.Counter(('Lucene.NET ' if id.startswith('net-') else '') + item['kind'] for id, item in found.items())))
    refs = [f'+refs/pull/{id}/head:refs/pull/{id}' for id, item in found.items() if item['kind'] == 'pull' and not id.startswith('net-')] + [f'+refs/heads/{b}:refs/heads/{b}' for b in (LINE, NEXT)]
    for i in range(0, len(refs), 150): java('fetch', '-q', '--no-tags', '--no-write-fetch-head', 'github', *refs[i:i + 150])
    (DATA / 'open.json').write_text(json.dumps(found, ensure_ascii=False), encoding='utf-8')
    gone = [id for id, row in rows().items() if row['verdict'] in FOLLOWED and row['kind'] != 'commit' and id not in found]; closed = {}
    for i in range(0, len(gone), 40):
        for project, prefix in (('lucene', ''), ('lucenenet', 'net-')):
            some = [id for id in gone[i:i + 40] if id.startswith('net-') == bool(prefix)]
            if some:
                state = ask('{repository(owner:"apache",name:"%s"){%s}}' % (project, ' '.join(f'n{id.removeprefix("net-")}:issueOrPullRequest(number:{id.removeprefix("net-")}){{{STATE}}}' for id in some)))['repository']
                closed.update({prefix + key[1:]: value for key, value in state.items()})
    (DATA / 'closed.json').write_text(json.dumps(closed, ensure_ascii=False), encoding='utf-8')


def known(): return json.loads((DATA / 'open.json').read_text(encoding='utf-8'))


# ---- what Java's git knows

def ours():
    """finds the C# file for a Java one, if it is in the build"""
    out, twins = [], collections.defaultdict(list)
    for project in (*MODULES.values(), *(p for p in map(str, pathlib.Path().glob('Lucene.Tests*')))):
        for file in pathlib.Path(project).glob('*.csproj'):
            for rule in re.findall(r'<Compile Remove="([^"]+)"', file.read_text(encoding='utf-8')):
                for part in rule.split(';'): out.append(re.compile(re.escape(project + '/' + part.strip().replace('\\', '/')).replace(r'\*\*/', '(.*/)?').replace(r'\*\*', '.*').replace(r'\*', '[^/]*')))
    for path in run('git', 'ls-files', '*.cs').splitlines():
        parts = path.split('/')
        if not any(rule.fullmatch(path) for rule in out): twins[parts[0], parts[-2].lower() if len(parts) > 2 else '', parts[-1][:-3].lower()].append(path)

    def find(path):
        match = re.match(r'lucene/(analysis/common|[\w-]+)/src/(java|test)/(.*)/(\w+)\.java$', path)
        if not match or match[1] not in MODULES: return None
        project = MODULES[match[1]] if match[2] == 'java' else 'Lucene.Tests' + MODULES[match[1]].removeprefix('Lucene')
        return next(iter(twins.get((project, match[3].split('/')[-1].lower(), match[4].lower())) or twins.get((project, '', match[4].lower())) or []), None)
    return find


def base(number): return java('merge-base', NEXT, f'refs/pull/{number}', check=False).strip()


def files(number, find):
    """the files of ours that a pull request touches, new files in our modules, and the rest"""
    start, touched, new, other = base(number), [], [], []
    if not start: return touched, new, ['no common history with main']
    for line in java('diff', '--name-status', '--no-renames', start, f'refs/pull/{number}').splitlines():
        status, path = line.split('\t', 1); twin = find(path)
        if twin: touched.append(twin)
        elif status == 'A' and path.endswith('.java') and any(path.startswith(f'lucene/{module}/src/') for module in MODULES): new.append(path)
        elif not path.endswith('CHANGES.txt'): other.append(path)
    return touched, new, other


def commits(since, line):
    paths = [f'lucene/{module}/src' for module in MODULES]
    for entry in java('log', '--reverse', '--no-merges', '--format=%h%x09%cs%x09%s', f'{since}..{line}', '--', *paths).splitlines():
        name, date, title = entry.split('\t', 2); numbers = re.findall(r'#(\d+)', title)
        yield name, date, title, numbers[-1] if numbers else None


# ---- the commands

def by_rule(item, id, find):
    """the verdicts that need nobody: nothing of what we have is touched"""
    if item['kind'] == 'pull':
        if id.startswith('net-'): return None
        touched, new, other = files(id, find)
        if touched or new: return None
        places = collections.Counter(re.sub(r'^lucene/(analysis/[\w-]+|[\w-]+)/.*', r'\1', path) if path.startswith('lucene/') else path.split('/')[0] for path in other)
        return 'other', 'no', 'touches nothing we have, only ' + ', '.join(sorted(places)[:5]) if places else 'only the list of changes'
    modules = {l['name'].removeprefix('module:') for l in item['labels']['nodes'] if l['name'].startswith('module:')}; labels = {l['name'] for l in item['labels']['nodes']}
    if modules and not any(m.startswith(('core', 'analysis', 'quer', 'test-framework', 'misc', 'codecs')) for m in modules): return 'other', 'no', 'not in our build: ' + ', '.join(sorted(modules))
    if not modules and any(l == 'website' or l.startswith('tool:') for l in labels): return 'build', 'no', "only the website, the build or the tools of the Java project"
    return None


def news():
    table, items, find = rows(), known(), ours()
    ledger = [line.split('\t') for line in LEDGER.read_text(encoding='utf-8').splitlines()[1:]]; listed = {row[0] for row in ledger}
    print(f'== {LINE}, commits to port ({java("log", "-1", "--format=%h of %cs", LINE).strip()})')
    early = {id for id, row in table.items() if row['verdict'] == 'taken'}
    for name, date, title, number in commits(ledger[-1][0], LINE):
        if name not in listed: print(f'{name} {date} {title}' + ('   <-- WE HAVE IT ALREADY' if number in early else ''))
    todo = [row for row in ledger if row[5] == 'todo']
    if todo: print('still to do in the ledger:', *(f'{row[0]} {row[7]}' for row in todo), sep='\n  ')
    start = java('merge-base', NEXT, LINE).strip(); there = set(re.findall(r'#(\d+)', java('log', '--format=%s %b', f'{start}..{LINE}') + ' '.join(row[7] for row in ledger)))  # a commit picked over may have a number of its own, and names the first in its text
    print(f'\n== {NEXT}, commits that {LINE} does not have, not judged yet')
    for name, date, title, number in commits(start, NEXT):
        if number not in there and (number or name) not in table and not (number is None and title in {row[7] for row in ledger}): print(f'{name} {date} {title}')
    fresh = [id for id in items if id not in table]
    with concurrent.futures.ThreadPoolExecutor(8) as pool: ruled = {id: verdict for id, verdict in zip(fresh, pool.map(lambda id: by_rule(items[id], id, find), fresh)) if verdict}
    for id, verdict in ruled.items(): write(table, id, *verdict, items)
    if ruled: save(table)
    print(f'\n== new and not judged yet: {len(fresh) - len(ruled)}; {len(ruled)} more were nothing we have')
    for id in sorted((id for id in fresh if id not in ruled), key=lambda id: items[id]['createdAt'], reverse=True): print(f"{id:>9} {items[id]['kind']:<5} {items[id]['createdAt'][:10]} {items[id]['title'][:120]}")
    print('\n== changed since we judged them')
    for id, row in table.items():
        if row['verdict'] in FOLLOWED and id in items and items[id]['version'] != row['version']: print(f"{id:>9} {row['verdict']:<5} {row['version']} -> {items[id]['version']}  {row['title'][:90]}")
    print('\n== closed since we judged them')
    for id, state in json.loads((DATA / 'closed.json').read_text(encoding='utf-8')).items():
        if table.get(id, {}).get('verdict') in FOLLOWED:
            by = ', '.join(f"#{p['number']} ({p['state'].lower()})" for p in state.get('closedByPullRequestsReferences', {}).get('nodes', []))
            print(f"{id:>9} {table[id]['verdict']:<5} {state['state'].lower()} {(state.get('stateReason') or '').lower()} {(state.get('closedAt') or '')[:10]} {((state.get('mergeCommit') or {}).get('oid') or '')[:11]} {by}  {table[id]['title'][:90]}")
    marked = set(re.findall(re.escape(MARK) + r'(\d+)', run('git', 'grep', '-hE', MARK, '--', '*.cs', check=False)))
    silent = {id for id in early - marked if table[id]['what'] != 'test' and not table[id]['note'].startswith('by #')}  # an issue names its pull request
    if silent: print('\n== taken, but no place in the code says so:', *sorted(silent))
    if marked - early: print('\n== marked in the code as ours, but not "taken" in the table:', *sorted(marked - early))


def show(*ids):
    table, items, find = rows(), known(), ours()
    who = lambda x: (x.get('author') or {}).get('login') or 'ghost'
    for id in ids:
        item = items.get(id) or sys.exit(f'{id} is not open'); row = table.get(id)
        print(f"#{id} {item['title']}\n{item['kind']} by {who(item)}, opened {item['createdAt'][:10]}, last update {item['updatedAt'][:10]}, {', '.join(l['name'] for l in item['labels']['nodes']) or 'no labels'}" + (f", review: {item['reviewDecision']}" if item.get('reviewDecision') else '') + (', draft' if item.get('isDraft') else ''))
        if row: print(f"our verdict of {row['reviewed']}: {row['verdict']} ({row['what']}). {row['note']}")
        print('\n' + re.sub(r'(?s)<!--.*?-->', '', item['body'] or '').replace('\r', '').strip() + '\n')
        talk = [(c['createdAt'], who(c), c['body'], '') for c in item['comments']['nodes'] if who(c) != 'github-actions'] + [(c['createdAt'], who(c), c['body'], f" ({c['state'].lower()})") for c in item.get('reviews', {}).get('nodes', []) if c['body'] or c['state'] != 'COMMENTED']
        for date, name, body, state in sorted(talk): print(f'--- {date[:10]} {name}{state}\n{body.strip()}\n')
        if item['kind'] == 'pull' and not id.startswith('net-'):
            touched, new, other = files(id, find)
            print('ours:', *touched, sep='\n  '); print('new in Java:', *new, sep='\n  '); print('not in our build:', *other[:20], sep='\n  ')
            print(java('diff', '--no-renames', base(id), f'refs/pull/{id}', '--', *(f'lucene/{module}/src' for module in MODULES)))


def note(*given):
    table, items = rows(), known()
    for name, date, title, number in commits(java('merge-base', NEXT, LINE).strip(), NEXT): items.setdefault(number or name, {'kind': 'commit', 'version': name, 'title': title})
    lines = [line.split('\t') for line in pathlib.Path(given[0]).read_text(encoding='utf-8-sig').splitlines() if line.strip()] if len(given) == 1 else [given]
    for line in lines:
        if len(line) != 4: sys.exit(f'needs id, what, verdict and note: {line}')
        write(table, *line, items)
    save(table); print(len(lines), 'written;', dict(collections.Counter(row['verdict'] for row in table.values())))


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    commands = {'fetch': fetch, 'news': news, 'show': show, 'note': note, 'range': lambda number: print(f'{base(number)}..refs/pull/{number}')}
    if len(sys.argv) < 2 or sys.argv[1] not in commands: sys.exit(__doc__)
    commands[sys.argv[1]](*sys.argv[2:])
