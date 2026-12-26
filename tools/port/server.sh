#!/bin/bash
# Builds, tests and measures on a Linux server, in containers that stand behind everything else there (docs/workspace.md). .env names it (.env.example).
#
#   server.sh sync <name> [commit]                  puts a commit, HEAD if none is given, into a checkout of that name on the server
#   server.sh run <name> <command>                  runs a command in it, without a network; NET=1 gives it one, CPUS and MEMORY change the limits
#   server.sh tests <name> [regex of classes]       builds, runs both gate programs and the thirteen test projects, compares with the baseline; results
#                                                   in .tmp/server/<name>
#   server.sh speed <old> <new> <rounds> [options]  runs speed-check of two checkouts in turn, on a core that nothing else of ours uses;
#                                                   a run that others on the server disturbed is repeated (turns.cs)
#   server.sh drop <name>                           removes a checkout and its results
set -e
settings=$(dirname "$(git rev-parse --path-format=absolute --git-common-dir)")/.env
[ -f "$settings" ] || { echo "There is no $settings. Copy .env.example there, and name your server in it"; exit 1; }
. <(tr -d '\r' < "$settings")
home=$SERVER_FOLDER
on() { ssh -p $SERVER_PORT -o BatchMode=yes -o StrictHostKeyChecking=yes -o ConnectTimeout=15 -o ServerAliveInterval=30 $SERVER "$@"; }

image='FROM mcr.microsoft.com/dotnet/sdk:11.0-resolute
RUN apt-get update -qq && apt-get install -y -qq --no-install-recommends nodejs git libgomp1 procps > /dev/null && rm -rf /var/lib/apt/lists/*
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_CLI_USE_MSBUILD_SERVER=0 MSBUILDDISABLENODEREUSE=1 NUGET_PACKAGES=/nuget'

# The slice yields to every other program on the server
box() {
  local name=$1 cpus=$2 memory=$3 network=$4; shift 4
  on "systemctl start lucene.slice; [ \$(systemctl show -p CPUWeight --value lucene.slice) = 1 ] || systemctl set-property --runtime lucene.slice CPUWeight=1 IOWeight=1 AllowedCPUs=$SERVER_CPUS,$SERVER_SPEED_CPUS MemoryMax=$SERVER_MEMORY MemorySwapMax=0 TasksMax=20000
exec docker run --rm --init --name lucene-$name-\$\$ --cgroup-parent lucene.slice --cpuset-cpus $cpus --memory $memory --memory-swap $memory --oom-score-adj 1000 --network $network \
  -v $home/work:/work -v $home/repo.git:$home/repo.git:ro -v $home/nuget:/nuget -v $home/out:/out --tmpfs /tmp:exec,size=10g -w /work/$name lucene-work bash -c $(printf %q "$*")"
}
build() { box "$1" $SERVER_CPUS 16g bridge "set -o pipefail; ( $2 ) 2>&1 | { grep -E ' (error|warning) |rror\(s\)|Elapsed' || :; } | sort -u"; }

command=$1; name=$2; shift 2 || { sed -n '2,11s/^# \{0,1\}//p' "$0"; exit 1; }
case $command in
  sync)
    commit=$(git rev-parse "${1:-HEAD}^{commit}")
    on "mkdir -p $home/work $home/nuget $home/out; [ -d $home/repo.git ] || git init -q --bare $home/repo.git; docker image inspect lucene-work > /dev/null 2>&1 || docker build -q -t lucene-work -" <<< "$image"
    git push -q --force "ssh://$SERVER:$SERVER_PORT$home/repo.git" "$commit:refs/heads/work/$name"
    on "cd $home/repo.git && if [ -d $home/work/$name ]; then git -C $home/work/$name checkout -q -f --detach work/$name; else git worktree prune; git worktree add -q --detach $home/work/$name work/$name; fi; git -C $home/work/$name log -1 --format='%h %s'"
    ;;
  run) box "$name" "${CPUS:-$SERVER_CPUS}" "${MEMORY:-16g}" "$([ -n "$NET" ] && echo bridge || echo none)" "$@" ;;
  tests)
    build "$name" "dotnet build Lucene.sln -c Release && for c in query-check writer-check; do dotnet build tools/port/\$c.cs -o /out/checks/$name/\$c; done"
    # writer-check counts what reaches the disk, so it needs a real one
    box "$name" $SERVER_CPUS 20g none "mkdir -p /out/$name /out/tmp; for c in query-check writer-check; do TMPDIR=/out/tmp dotnet /out/checks/$name/\$c/\$c.dll | grep -v '^ok'; done
      for p in TestFramework QueryParser Misc Queries Codecs Facet Memory Highlighter Join Grouping Suggest Analysis ''; do p=Lucene.Tests\${p:+.\$p}; node tools/port/run-tests.mjs run . \$p /out/$name/\$p.tsv --jobs \$(nproc) --timeout 200 --filter $(printf %q "${1:-.}") | tail -1; done
      for p in /out/$name/*.tsv; do echo \"== \$(basename \$p .tsv)\"; node tools/port/run-tests.mjs compare tools/port/baseline/\$(basename \$p) \$p || worse=1; done; exit \${worse:-0}" || worse=1
    mkdir -p ".tmp/server/$name"; scp -q -P $SERVER_PORT "$SERVER:$home/out/$name/*" ".tmp/server/$name/"
    exit ${worse:-0}
    ;;
  speed)
    new=$1 rounds=$2; shift 2
    for k in "$name" "$new"; do build "$k" "dotnet build tools/port/speed-check.cs -c Release -o /out/speed/$k"; done
    build "$new" "dotnet build tools/port/turns.cs -o /out/speed/turns"
    box "$new" $SERVER_SPEED_CPUS 8g none "rm -rf /out/speed/runs; dotnet /out/speed/turns/turns.dll $rounds /out/speed/runs /out/speed/$name/speed-check.dll /out/speed/$new/speed-check.dll $(printf '%q ' "$@")"
    ;;
  drop) on "docker ps -q --filter name=lucene-$name- | xargs -r docker kill > /dev/null; git -C $home/repo.git worktree remove --force $home/work/$name; git -C $home/repo.git branch -q -D work/$name; rm -rf ${home:?}/out/${name:?} $home/out/checks/$name $home/out/speed/$name" ;;
  *) sed -n '2,11s/^# \{0,1\}//p' "$0"; exit 1 ;;
esac
