#!/bin/bash
# Shows by perf in which methods a measure of speed-check spends its time, and which of them allocate. Needs Linux and perf.
# usage: profile.sh <speed-check.dll> <regex that names one measure> [speed-check arguments...]
set -e
program=$1; measure=$2; shift 2
work=$(mktemp -d)
# perf reads the names of the compiled methods from /tmp/perf-<process>.map; mapping the code twice would hide them
DOTNET_PerfMapEnabled=1 DOTNET_EnableWriteXorExecute=0 dotnet "$program" "$@" --only "$measure" --loop 14 > "$work/out" &
trap 'kill %1 2> /dev/null; rm -rf "$work"' EXIT
until grep -q "index, merge" "$work/out"; do sleep 0.5; done
sleep 4
process=$(sed -n 's/.*process \([0-9]*\)$/\1/p' "$work/out")
perf record -q -e cpu-clock -F 1999 -g -p "$process" -o "$work/data" -- sleep 8 > /dev/null 2>&1
wait %1
tail -1 "$work/out"
perf report -i "$work/data" --stdio --no-children -g none --percent-limit 0.8 2> /dev/null | grep -v '^#\|^$' | sed 's/dotnet *\[JIT\] tid [0-9]* *\[\.\] //' | cut -c1-180
echo "For whom libc clears and copies memory, mostly for new objects:"
perf script -i "$work/data" -F ip,sym,dso 2> /dev/null | awk '
  /^$/ { if (top ~ /libc\.so/ && who != "") n[who]++; stacks++; top = who = ""; next }
  top == "" { top = $0 }
  who == "" && match($0, /\[(Lucene|Dummy|speed-check)[A-Za-z.]*\] [^(]*/) { who = substr($0, RSTART, RLENGTH) }
  END { for (w in n) printf "%6.2f%%  %s\n", 100 * n[w] / stacks, w }' | sort -rn | head -12
rm -f /tmp/perf-"$process".map /tmp/perfinfo-"$process".map
