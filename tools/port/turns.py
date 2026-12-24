"""Runs two builds of a measuring program in turn on a machine that others use too, and repeats every run that they disturbed.

usage: python3 turns.py <rounds> <folder for the results> <old.dll> <new.dll> [options for the program...]

Both programs have to know "--out <file>", which writes lines of a name and a number with a tab between them, and "compare <files> <files>",
as speed-check does. A run counts only if the other processors were mostly idle and our threads hardly ever waited for ours. Linux only.
"""
import os
import pathlib
import subprocess
import sys
import time

OTHERS_BUSY = 0.25  # share of the processors that are not ours
WE_WAITED = 0.01  # share of the time
PATIENCE = 40  # minutes for one run to come out undisturbed


def processors():
    """busy and total ticks of the processors we may not use"""
    ours = os.sched_getaffinity(0); busy = total = 0
    for line in open('/proc/stat'):
        name, *ticks = line.split()
        if name.startswith('cpu') and name != 'cpu' and int(name[3:]) not in ours:
            ticks = [int(t) for t in ticks[:8]]; total += sum(ticks); busy += sum(ticks) - ticks[3] - ticks[4]
    return busy, total


def waited():
    """microseconds in which one of our threads was ready and had no processor"""
    try: return int(open('/sys/fs/cgroup/cpu.pressure').readline().rsplit('total=', 1)[1])
    except (OSError, IndexError): return 0


def run(dll, out, options):
    start = time.monotonic(); tries = 0
    while True:
        tries += 1; busy, total = processors(); wait, clock = waited(), time.monotonic()
        with open(f'{out}.log', 'w') as log: failed = subprocess.run(['dotnet', dll, *options, '--out', out], stdout=log, stderr=subprocess.STDOUT).returncode
        if failed: sys.exit(f'{dll} failed:\n' + open(f'{out}.log').read()[-2000:])
        after, all_ticks = processors(); others = (after - busy) / max(1, all_ticks - total); share = (waited() - wait) / 1e6 / (time.monotonic() - clock)
        if others <= OTHERS_BUSY and share <= WE_WAITED: return tries
        print(f'   {pathlib.Path(out).stem}: disturbed, the others used {others:.0%} of their processors, we waited {share:.1%} of the time. Again', flush=True)
        if time.monotonic() - start > PATIENCE * 60: sys.exit('the machine does not get quiet; the results so far are in the folder')
        time.sleep(min(60, 10 * tries))


def main(rounds, folder, old, new, *options):
    folder = pathlib.Path(folder); folder.mkdir(parents=True, exist_ok=True); files = {'old': [], 'new': []}; tries = 0
    for i in range(1, int(rounds) + 1):
        for kind, dll in (('old', old), ('new', new)):
            out = folder / f'{kind}-{i}.tsv'; tries += run(dll, str(out), options); files[kind].append(str(out))
    subprocess.run(['dotnet', new, 'compare', ','.join(files['old']), ','.join(files['new'])], check=True)
    read = lambda f: dict(line.split('\t')[:2] for line in open(f, encoding='utf-8') if '\t' in line); runs = {kind: [read(f) for f in names] for kind, names in files.items()}
    print(f'\nsingle runs, old | new; {tries} runs for {2 * int(rounds)} that count')
    for name in runs['new'][0]:
        print(f'{name:<34}' + '  |'.join(''.join(f'{float(r[name]):10.1f}' if name in r else f'{"-":>10}' for r in runs[kind]) for kind in ('old', 'new')))


if __name__ == '__main__':
    if len(sys.argv) < 5: sys.exit(__doc__)
    main(*sys.argv[1:])
