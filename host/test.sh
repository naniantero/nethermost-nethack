#!/bin/sh
# Black-box test of the headless host (ADR 0002): a game ends without killing
# the process, a second game runs in the same process, and a Background save
# is restored by the next run. Each case gets a fresh runtime directory.
set -u
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
NH="$ROOT/third_party/NetHack"
HOST="$ROOT/host/nh_host"
TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT
fails=0

fresh_runtime() { # $1 = dir
    mkdir -p "$1/save"
    cp "$NH/dat/nhdat" "$NH/dat/symbols" "$NH/sys/libnh/sysconf" "$1/"
    (cd "$1" && touch perm record logfile xlogfile livelog)
}
check() { # $1 = name, $2 = condition result (0 ok), $3 = log
    if [ "$2" -eq 0 ]; then echo "✅ $1"; else echo "❌ $1"; tail -20 "$3"; fails=$((fails + 1)); fi
}

# 1+2: quit ends game 1, host lives, game 2 starts and plays, process exits 0.
RT="$TMP/rt1"; fresh_runtime "$RT"
"$HOST" "$RT" "llll@Q" "jjkk@Q" >"$TMP/1.out" 2>&1; st=$?
grep -q "game 1 ended" "$TMP/1.out"; check "game 1 ends, control returns to host" $? "$TMP/1.out"
[ "$(grep -c '^hero=' "$TMP/1.out")" -eq 2 ] && grep -q "game 2 ended" "$TMP/1.out"
check "game 2 starts and plays in the same process" $? "$TMP/1.out"
[ "$(grep -c 'You are a neutral human Valkyrie' "$TMP/1.out")" -eq 2 ] && ! grep -q "tutorial" "$TMP/1.out"
check "game 2 gets the same options as game 1" $? "$TMP/1.out"
[ $st -eq 0 ]; check "host exits 0 (status $st)" $? "$TMP/1.out"

# 3: Background save mid-game, then a new host process restores it.
RT="$TMP/rt2"; fresh_runtime "$RT"
"$HOST" "$RT" "llllj@S" >"$TMP/2a.out" 2>&1
ls "$RT"/save/* >/dev/null 2>&1; check "background save writes a save file" $? "$TMP/2a.out"
"$HOST" "$RT" "@Q" >"$TMP/2b.out" 2>&1
grep -q "Restoring save file" "$TMP/2b.out"; check "next host run restores the save" $? "$TMP/2b.out"
a="$(grep '^hero=' "$TMP/2a.out" | tail -1)"; b="$(grep '^hero=' "$TMP/2b.out" | head -1)"
[ -n "$a" ] && [ "$a" = "$b" ]; check "restored hero matches saved hero ($a / $b)" $? "$TMP/2b.out"

# 4: Background save, then the next game in the same process restores it
# (mobile: the app resumes without being killed).
RT="$TMP/rt3"; fresh_runtime "$RT"
"$HOST" "$RT" "lljj@S" "@Q" >"$TMP/3.out" 2>&1; st=$?
a="$(grep '^hero=' "$TMP/3.out" | sed -n 1p)"; b="$(grep '^hero=' "$TMP/3.out" | sed -n 2p)"
[ $st -eq 0 ] && grep -q "Restoring save file" "$TMP/3.out" && [ -n "$a" ] && [ "$a" = "$b" ]
check "same process restores its own Background save ($a / $b)" $? "$TMP/3.out"

# 5: a Background save then more games leak nothing (status buffers were
# skipped by freedynamicdata() once the hang-up window procs were installed;
# monsters' inventories were skipped when freeing without a save: each quit
# game is another chance to have a monster carrying something).
if command -v leaks >/dev/null 2>&1; then
    RT="$TMP/rt4"; fresh_runtime "$RT"
    MallocStackLogging=1 leaks --atExit -- "$HOST" "$RT" "lljj@S" "@Q" "@Q" "@Q" "@Q" "@Q" >"$TMP/4.out" 2>&1
    grep -E "leaks? for|ROOT LEAK" "$TMP/4.out" | head -20 >"$TMP/4.sum"
    grep -q ": 0 leaks for" "$TMP/4.sum"; check "no leaks after Background save + more games" $? "$TMP/4.sum"
else
    echo "skipped: leak check (no leaks tool)"
fi

# 6: combat events. Wizard mode makes a jackal next to the Hero (^G), the
# Hero fights in every direction until it dies. The Core records what the
# Hero sees: hits/misses on the jackal, the kill, the jackal's attacks.
wiz_runtime() { # $1 = dir
    fresh_runtime "$1"
    sed -i '' 's/^WIZARDS=.*/WIZARDS=*/' "$1/sysconf"
}
FIGHT="FhFjFkFlFyFuFbFnFhFjFkFlFyFuFbFnFhFjFkFlFyFuFbFnFhFjFkFlFyFuFbFn"
RT="$TMP/rt5"; wiz_runtime "$RT"
NH_HOST_WIZARD=1 "$HOST" "$RT" "$(printf '\007')@Gjackal;$FIGHT@Q" >"$TMP/5.out" 2>&1
grep -qE '^event kind=hero_(hit|miss) ' "$TMP/5.out"
check "jackal attacks the Hero: hero_hit/hero_miss events" $? "$TMP/5.out"
awk '/^event kind=(hit|miss) /{ if (match($0, /at=\(-?[0-9]+,-?[0-9]+\)/)) { a=substr($0, RSTART+4, RLENGTH-5) }
     if (match($0, /from=\(-?[0-9]+,-?[0-9]+\)/)) { f=substr($0, RSTART+6, RLENGTH-7) }
     split(a, A, ","); split(f, F, ","); dx=A[1]-F[1]; dy=A[2]-F[2]
     if (dx*dx <= 1 && dy*dy <= 1 && dx*dx+dy*dy > 0) ok=1 } END { exit !ok }' "$TMP/5.out"
check "Hero's blows give hit/miss events next to the Hero" $? "$TMP/5.out"
grep -qE '^event kind=kill .*mon=jackal$' "$TMP/5.out"
check "jackal's death gives a kill event" $? "$TMP/5.out"

RT="$TMP/rt6"; wiz_runtime "$RT"
NH_HOST_WIZARD=1 "$HOST" "$RT" "@B$(printf '\007')@Gjackal;$FIGHT@Q" >"$TMP/6.out" 2>&1
grep -q "Create what kind" "$TMP/6.out" && ! grep -qE '^event kind=(hit|miss|kill) ' "$TMP/6.out"
check "blind Hero's fight gives no monster events" $? "$TMP/6.out"

[ $fails -eq 0 ] && echo "all passed" || echo "$fails failed"
exit $fails
