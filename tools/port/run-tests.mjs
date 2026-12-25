#!/usr/bin/env node
import { spawn, execFileSync } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';

const usage = `usage:
  node run-tests.mjs run <checkout> <test project> <out.tsv> [--jobs 8] [--timeout 60] [--filter <regex>] [--container <name>]
  node run-tests.mjs compare <before.tsv> <after.tsv> [--filter <regex>]
  node run-tests.mjs merge <out.tsv> <run.tsv>...        every test that failed in at least one of the runs

run writes the tests that were skipped, each with its reason, into <out.tsv>.skipped.
--container runs the classes in a running Linux container that holds the build output in /tests/<test project>.`;

function options(argv) {
  const named = {};
  const rest = [];
  for (let i = 0; i < argv.length; i += 1) {
    if (argv[i].startsWith('--')) {
      named[argv[i].slice(2)] = argv[i + 1];
      i += 1;
    } else {
      rest.push(argv[i]);
    }
  }
  return { named, rest };
}

function runClass([exe, ...before], name, seconds, temp) {
  return new Promise((resolve) => {
    const env = { ...process.env, TEMP: temp, TMP: temp };
    const child = spawn(exe, [...before, '-class', name, '-noColor', '-noLogo'], { env, cwd: temp });
    const started = Date.now();
    let text = '';
    let timedOut = false;
    const timer = setTimeout(() => {
      timedOut = true;
      child.kill();
    }, seconds * 1000);
    child.stdout.on('data', (data) => (text += data));
    child.stderr.on('data', (data) => (text += data));
    child.on('close', () => {
      clearTimeout(timer);
      const count = (key) => Number(new RegExp(`${key}: (\\d+)`).exec(text)?.[1] ?? 0);
      const finished = /Total: \d+/.test(text);
      const failures = [...text.matchAll(/^\s+(.+) \[FAIL\]\r?\n(.*)/gm)].map((match) => ({
        test: match[1].slice(name.length + 1),
        slow: /Test execution timed out after/.test(match[2]),
      }));
      const list = (slow) => [...new Set(failures.filter((item) => item.slow === slow).map((item) => item.test.replace(/[\t\r\n]/g, ' ')))];
      const slow = failures.filter((item) => item.slow).length;
      resolve({
        name,
        state: timedOut ? 'timeout' : finished ? 'done' : 'crash',
        total: count('Total'),
        failed: count('Failed') + count('Errors') - slow,
        slow,
        skipped: count('Skipped'),
        skips: [...text.matchAll(/^\s+(.+) \[SKIP\]\r?\n\s+(.*)/gm)].map((match) => `${match[1]}\t${match[2]}`),
        seconds: ((Date.now() - started) / 1000).toFixed(1),
        names: list(false).join('|'),
        slowNames: list(true).join('|'),
        text,
      });
    });
  });
}

function summary(rows) {
  const sum = (key) => rows.reduce((total, row) => total + Number(row[key]), 0);
  const states = (state) => rows.filter((row) => row.state === state).length;
  const total = sum('total');
  const failed = sum('failed');
  const slow = sum('slow');
  const skipped = sum('skipped');
  return `classes ${rows.length}: done ${states('done')}, timeout ${states('timeout')}, crash ${states('crash')}; tests ${total}: passed ${total - failed - slow - skipped}, failed ${failed}, over their own time limit ${slow}, skipped ${skipped}`;
}

async function run([checkout, project, out], named) {
  const root = path.resolve(checkout);
  const [, framework] = fs.readFileSync(path.join(root, project, `${project}.csproj`), 'utf8').match(/<TargetFramework>(.+?)</);
  const nightly = /^true$/i.test(process.env['tests.nightly'] ?? '');
  const seconds = Number(named.timeout ?? (nightly ? 600 : 60));
  const exe = named.container
    ? ['docker', 'exec', ...(nightly ? ['-e', 'tests.nightly=true'] : []), named.container, 'timeout', '-s', 'KILL', String(seconds), 'dotnet', `/tests/${project}/${project}.dll`]
    : [path.join(root, project, 'bin', 'Release', framework, process.platform === 'win32' ? `${project}.exe` : project)];
  const temp = path.join(path.dirname(path.resolve(out)), `temp-${project}-${process.pid}`);
  fs.mkdirSync(temp, { recursive: true });
  const logs = `${path.resolve(out)}.log`;
  fs.writeFileSync(logs, '');
  const listed = execFileSync(exe[0], [...exe.slice(1), '-list', 'classes'], { encoding: 'utf8', maxBuffer: 1e8 });
  const filter = new RegExp(named.filter ?? '.');
  const queue = listed
    .split(/\r?\n/)
    .map((line) => line.trim())
    .filter((line) => /^[A-Z][\w.+`]+$/.test(line) && filter.test(line));
  const rows = [];
  const worker = async () => {
    for (let name = queue.shift(); name; name = queue.shift()) {
      const row = await runClass(exe, name, seconds, temp);
      rows.push(row);
      if (row.state !== 'done' || row.failed + row.slow > 0) {
        fs.appendFileSync(logs, `===== ${name} ${row.state}\n${row.text.slice(-60000)}\n`);
      }
    }
  };
  await Promise.all(Array.from({ length: Number(named.jobs ?? 8) }, worker));
  // Other programs may have taken the machine meanwhile. What ran out of time gets a second chance, alone and with twice the time.
  for (const [index, row] of rows.entries()) {
    if (row.state !== 'timeout' && row.slow === 0) continue;
    const again = await runClass(exe, row.name, seconds * 2, temp);
    const better = again.state === 'done' && again.slow === 0;
    console.log(`${row.name} ran out of time (${row.slowNames || 'the whole class'}). Alone: ${better ? `done in ${again.seconds} s, ${again.failed} failed` : 'again'}`);
    if (better) rows[index] = again;
  }
  save(out, rows);
  fs.writeFileSync(`${path.resolve(out)}.skipped`, rows.flatMap((row) => row.skips).sort().map((line) => `${line}\n`).join(''));
  fs.rmSync(temp, { recursive: true, force: true, maxRetries: 3 });
  console.log(`${project}: ${summary(rows)}`);
}

function save(file, rows) {
  rows.sort((a, b) => a.name.localeCompare(b.name));
  const columns = ['name', 'state', 'total', 'failed', 'slow', 'skipped', 'seconds', 'names', 'slowNames'];
  fs.writeFileSync(file, `${[columns, ...rows.map((row) => columns.map((key) => row[key]))].map((line) => line.join('\t')).join('\n')}\n`);
}

function load(file) {
  const [head, ...lines] = fs.readFileSync(file, 'utf8').replace(/\n$/, '').split('\n');
  const columns = head.split('\t');
  return new Map(
    lines.map((line) => {
      const row = Object.fromEntries(line.split('\t').map((value, index) => [columns[index], value]));
      return [row.name, row];
    }),
  );
}

function compare([before, after], named) {
  const filter = new RegExp(named.filter ?? '.');
  const old = new Map([...load(before)].filter(([name]) => filter.test(name)));
  const now = load(after);
  const names = (row) => new Set(row.names.split('|').filter(Boolean));
  let worse = 0;
  for (const [name, row] of old) {
    const next = now.get(name);
    if (!next) {
      console.log(`gone     ${name}`);
      continue;
    }
    const fresh = [...names(next)].filter((test) => !names(row).has(test));
    if (fresh.length > 0 || (row.state === 'done' && next.state !== 'done')) {
      worse += 1;
      console.log(`worse    ${name} ${row.state}->${next.state} ${fresh.join(' | ')}`);
    }
  }
  console.log(`before ${summary([...old.values()])}`);
  console.log(`after  ${summary([...now.values()])}`);
  console.log(`classes worse: ${worse}; new classes: ${[...now.keys()].filter((name) => !old.has(name)).length}`);
  process.exitCode = worse > 0 ? 1 : 0;
}

function merge([out, ...runs]) {
  const merged = new Map();
  for (const file of runs) {
    for (const [name, row] of load(file)) {
      const known = merged.get(name) ?? row;
      const union = (key) => [...new Set(`${known[key]}|${row[key]}`.split('|').filter(Boolean))].sort();
      const [names, slowNames] = [union('names'), union('slowNames')];
      const most = (key) => Math.max(Number(known[key]), Number(row[key]));
      merged.set(name, {
        name,
        state: [known.state, row.state].includes('done') ? 'done' : row.state,
        total: most('total'),
        failed: names.length,
        slow: slowNames.length,
        skipped: most('skipped'),
        seconds: most('seconds'),
        names: names.join('|'),
        slowNames: slowNames.join('|'),
      });
    }
  }
  save(out, [...merged.values()]);
  console.log(`${runs.length} runs: ${summary([...merged.values()])}`);
}

const [command, ...argv] = process.argv.slice(2);
const { named, rest } = options(argv);
if (command === 'run' && rest.length === 3) {
  await run(rest, named);
} else if (command === 'compare' && rest.length === 2) {
  compare(rest, named);
} else if (command === 'merge' && rest.length > 1) {
  merge(rest);
} else {
  console.error(usage);
  process.exit(1);
}
