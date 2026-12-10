# 51 — Hazards found by reading (bugs, not cleanup)

Status: needs-triage
Category: hazard
Audit: main-bridge-core 4.8, 4.11; hud-views-a #61, #67, #68; hud-views-b §4; world3d 4.10, 4.12, 4.17

None was reproduced. Each needs `mattpocock-skills:diagnosing-bugs` (a failing test or a reproduction first), then its own ticket. Listed by how likely a player meets it.

1. S/Main.cs:1573-1578 `SendKey('i')` reads the last applied Snapshot, not what the Core is waiting for: `d` then `i` typed before the drop Menu's Snapshot arrives opens the Items view and the letter never reaches the Core. Same stale read for Ctrl-P (:1568) and `_aimed` (:1584-1585).
2. S/Main.cs:676-686 + 1028-1043: "New game" picked within the 1 s restart timer runs `StartGame` twice; the second reports "NetHack did not start" while a game runs.
3. S/Main.cs:688-701 `ResetForNewGame` leaves `_pick`, `_answers`, `_then`, `_aimed`, `_awaiting`, `_promptRing`… set; a `_then` from the dead game fires in the new one if the Hero starts on the same Tile (fixed by ticket 42a's `Clear()`).
4. `Favourites.Save()`/`NewcomerHints.Save()` run inside the Snapshot handler (S/Main.cs:489, 495, 1082) with no IOException guard: a full disk leaves the views half-applied and the Core's question unshown.
5. S/Main.cs:313: any file in `save/` (a `.DS_Store`) counts as "a save exists".
6. S/Main.cs:319-320: `Bridge.StartGame` false → `GD.PushError` only; the player sees an empty world. :376-405 ignored results, `FileAccess.Open` null → NullReferenceException; :1037-1040 a failed save delete makes "New game" restore the old game.
7. S/SettingsView.cs:135-141: the panel is placed once on Open; a window resize while Settings is open leaves it off-centre.
8. S/MessageHistoryWindow.cs:175-182 `async void` touching nodes after two awaited frames (guard is in ticket 30).
9. gdext/src/nethack_bridge.cpp:508-517: with all 63 window slots used, `shim_create_nhwindow` returns 64 as a valid id; :427-456 `iv[ni++ & 7]` wraps silently past 8 arguments; :238-239 the 257th queued Snapshot drops the oldest with its messages; bridge/nhbridge.c:316-323 `used += snprintf` relies on the `break` right after; :137-139 `nhb_menu_alloc(n ≤ 0)`.
10. gdext/src/nethack_bridge.cpp:593-595: a mistyped `#` command returns -1 with no message (unverified whether the Core prints its own).
11. S/LevelView.cs:1659-1673 `Reset()` leaves `_heroTween`, `_heroTile`, `_tileModels`, `_corpseTiles`, `_fogBlend` (the tween part is in ticket 23).
12. S/ItemMesh.cs:74 an unknown item kind builds an empty mesh with no log; S/LevelView.cs:1163-1179 a missing Hero model silently becomes a capsule → `GD.PushWarning` once.
13. S/HudText.cs:141 `IndexOf('}')` unchecked: an unbalanced `{` in a key hint throws.
14. T/RestartTest.cs:96-97 Unix-only API (CA1416); `game/Tests/*.cs` compile into the shipped assembly (no `Compile Remove` for export in game/NetHack3D.csproj): unverified whether an export excludes them.
15. No seed is set for the live suites (tests-hygiene B9): every run plays a different Level; `-- all` on 2026-12-10 had one order-dependent failure (`favs: the popover sits TipGap under the ★ button`, green when run alone).

## Added from audit/hud-cross.md (read from code, none reproduced)
16. S/Main.cs:1256-1343 `PadStep` has no `TextInput.IsOpen()` case: with the text prompt open the left stick moves the on-screen keyboard and also sends a move key to the Core (:1337-1341).
17. The "Hints are off" note is modal for the mouse and Enter/Space/Esc only (S/HintView.cs:174-184): other keys, pad B/Y/Start/D-pad ↑ and the stick act on the game behind it (S/Main.cs:1195-1202 comes last in the chain).
18. The message history window has no pad case in `PadButton`/`PadStep`: the pad plays the game behind the window.
19. S/Main.cs:787-790 hands key echoes to `Items.Key`/`Spells.Key`: a held Enter runs `Accept` twice (opens the verbs, then picks the first one); a held `*` flips the star.
20. S/RadialMenu.cs:303-326: a mouse-wheel notch dismisses an open ring (same class as the wheel-closes-Favourites fix in ticket 29).
21. S/GetposView.cs:132-145 verified: the getpos box is not re-placed on window resize, nor when the Here panel or hint banner changes height.
22. S/MenuOverlay.cs:477-482 PageUp/PageDown scroll the view but leave the cursor, so the next ↑/↓ jumps the list back.
