#!/bin/sh
# Black-box test of the headless host (ADR 0002): a game ends without killing
# the process, a second game runs in the same process, and a Background save
# is restored by the next run. Each case gets a fresh runtime directory.
set -u
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
NH="$ROOT/third_party/NetHack"
HOST="$ROOT/host/nh_host"
"$ROOT/host/build.sh" || { echo "❌ host build failed"; exit 1; } # never test a stale nh_host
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

# 7: inventory for the HUD. A Valkyrie starts with a wielded spear, a
# spare dagger and a worn small shield, BUC known (blessed or uncursed: random).
RT="$TMP/rt7"; fresh_runtime "$RT"
"$HOST" "$RT" "@Q" >"$TMP/7.out" 2>&1
grep -qE '^invent letter=a class=\) qty=1 buc=(blessed|uncursed) slot=weapon .*name=.*spear' "$TMP/7.out" \
    && grep -qE '^invent letter=b class=\) qty=1 buc=(blessed|uncursed) slot=alt_weapon .*name=.*dagger' "$TMP/7.out" \
    && grep -qE '^invent letter=c class=\[ qty=1 buc=(blessed|uncursed) slot=offhand .*name=.*small shield' "$TMP/7.out"
check "Valkyrie's starting inventory: letters, BUC, slots, names" $? "$TMP/7.out"

# An item the Hero hasn't identified the BUC of: the wish makes it cursed, the
# Hero doesn't know that, so the HUD must not either.
RT="$TMP/rt8"; wiz_runtime "$RT"
NH_HOST_WIZARD=1 "$HOST" "$RT" "$(printf '\027')@Gcursed dagger;@Q" >"$TMP/8.out" 2>&1
grep -E '^invent .*name=.*dagger' "$TMP/8.out" | grep -v 'slot=alt_weapon' >"$TMP/8.wish"
[ -s "$TMP/8.wish" ] && grep -q 'buc=unknown' "$TMP/8.wish" && ! grep -q 'cursed' "$TMP/8.wish"
check "wished cursed dagger: BUC unknown, not leaked" $? "$TMP/8.out"

# 8: spells for the HUD. A Priest knows the spell of each starting spellbook
# (random books) at full retention; Pw cost is 5 per spell level; fail is a
# percent. A Valkyrie knows none.
RT="$TMP/rt9"; fresh_runtime "$RT"
NH_HOST_ROLE=Priest "$HOST" "$RT" "@Q" >"$TMP/9.out" 2>&1
awk '/^invent .*class=\+/ { books++ }
     /^spell / { for (i = 2; i <= NF; i++) { split($i, kv, "="); v[kv[1]] = kv[2] }
     n++; if (v["letter"] == sprintf("%c", 96 + n) && v["level"] >= 1 && v["pw"] == 5 * v["level"] &&
         v["school"] ~ /^(attack|healing|divination|enchantment|clerical|escape|matter)$/ &&
         v["fail"] >= 0 && v["fail"] <= 100 && v["retention"] == "100%") good++ }
     END { exit !(books >= 1 && n == books && good == n) }' "$TMP/9.out"
check "Priest's spells: one per starting book; letter, level, school, Pw, fail, retention" $? "$TMP/9.out"
! grep -q '^spell ' "$TMP/7.out"; check "Valkyrie knows no spells" $? "$TMP/7.out"

# 9: status details for the HUD. A hilite rule on HP makes the Core send a
# percent and a colour (green = 2); a blinded Hero has the Blind condition.
RT="$TMP/rt10"; fresh_runtime "$RT"
NH_HOST_OPTIONS="statushilites:10,hilite_status:hitpoints/100%/green" "$HOST" "$RT" "@Q" >"$TMP/10.out" 2>&1
grep -qE '^status fld=hp text=HP:[0-9]+ color=2 percent=100 change=-?[0-9]+$' "$TMP/10.out"
check "HP status keeps the Core's colour and percent" $? "$TMP/10.out"
RT="$TMP/rt11"; fresh_runtime "$RT"
"$HOST" "$RT" "@Bs@Q" >"$TMP/11.out" 2>&1
grep -qE '^conditions=(.* )?Blind( |$)' "$TMP/11.out" && grep -q '^conditions=' "$TMP/7.out" \
    && ! grep -qE '^conditions=.*Blind' "$TMP/7.out"
check "conditions list: Blind when blinded, not otherwise" $? "$TMP/11.out"

# 10: seeding. Same NH_SEED, same keys: identical output; another seed differs.
seeded_run() { # $1 = name, $2 = seed
    RT="$TMP/seed$1"; fresh_runtime "$RT"
    NH_SEED="$2" "$HOST" "$RT" "llllj@Q" >"$TMP/seed$1.out" 2>&1
}
seeded_run a 42; seeded_run b 42; seeded_run c 43
# Whole output (map, hero, inventory, events), and both runs really played.
played() { grep -q '^hero=' "$1" && grep -q '^events=' "$1" && grep -q '^invent ' "$1"; }
played "$TMP/seeda.out" && played "$TMP/seedb.out" && cmp -s "$TMP/seeda.out" "$TMP/seedb.out"
check "seeded runs repeat" $? "$TMP/seedb.out"
played "$TMP/seedc.out" && ! cmp -s "$TMP/seeda.out" "$TMP/seedc.out"; check "seeds differ" $? "$TMP/seedc.out"

[ $fails -eq 0 ] && echo "all passed" || echo "$fails failed"
exit $fails
