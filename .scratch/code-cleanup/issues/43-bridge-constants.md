# 43 — Bridge: C and C# constants checked, shared shim plumbing

Status: claimed
Category: dup (native: rebuild with bridge/build.sh, gdext/build.sh, host/build.sh; run host/test.sh)
Risk: low for asserts and tests; medium for anything that changes the dylib: do the asserts first, as their own commit
Audit: main-bridge-core 1a (NHB_COLS/ROWS, NHB_COULDSEE), 2.7, 2.8, 2.9, 4.6 (native literals), 2.5 (CoreText)

## Canonical
Mirrors of the fork's structs/enums are pinned with `_Static_assert` in bridge/nhbridge.c (:201-207). C# enums that mirror C carry a `/// NHB_* in bridge/nhbridge.h` pointer (C/MapConstants.cs:14, 34, 44).

## Change
1. bridge/nhbridge.c: `_Static_assert(MAXBLSTATS == 27 && BL_CONDITION == 22, …)`; the 27 status key names move from host/nh_host.c:84-89 and gdext/src/nethack_bridge.cpp:55-56, 64-67 into `const char *nhb_status_key(int fld)`.
2. `BIND_CONSTANT`s for the `NHB_T_*`, `NHB_G_*` and flag values (gdext/src/nethack_bridge.cpp:643-644 already binds `NHB_COLS/ROWS`, unread); one in-engine check (fast suite) asserts `ClassDB` constants equal `TerrainKind`, `GlyphClass`, `TileFlags`, `MapConstants.Cols/Rows`. `TileFlags` gains `CouldSee = 2` (bridge/nhbridge.h:15 ships it; the enum is incomplete).
3. The shared extern block, `NHW_*`/`PICK_*`/`ECM_*` constants and the va_list decoder (host/nh_host.c:147-160 = gdext/src/nethack_bridge.cpp:426-458) → bridge/nhbridge.h/.c; the host gains the Bridge's `shim_add_menu` pointer case.
4. Native literals beside their declaration → `sizeof`/named constants (gdext/src/nethack_bridge.cpp:238, 687, 203, 465; host/nh_host.c:60-107).
5. Optional, after 1-4: C/CoreText.cs holding the Core's wording matched in several modules (the list in main-bridge-core 2.5), so a fork bump has one file to check. Only literals used in two or more files move.

## Proof
All three native builds; `host/test.sh`; `-- smoke`, `-- restart`; the new constants check.

## Comments
- 43a: `NHB_BL_FIELDS` (27) and `NHB_BL_CONDITION` (22) in bridge/nhbridge.h, pinned by `_Static_assert` to the fork's `MAXBLSTATS`/`BL_CONDITION` (it fails the build with 23); the 27 status keys live once in nhbridge.c behind `nhb_status_key(fld)`, which host/nh_host.c and gdext read instead of their own copies of the table and of `BL_FIELDS`/`BL_CONDITION`. Proof: bridge, host and gdext build; host/test.sh all passed; the host's status field names for the same keys ("llll@Q") are the same before and after; smoke, restart, sheet, hub green.
  Review: the key table uses designated initializers by the fork's own BL_* (a reorder can't mislabel a field, a rename fails to build); `nhb_status_key` says "Any thread."; the NHB_BL_* enum sits above `nhb_status_text`, the other BL_*-indexed function, which now range-checks against `NHB_BL_FIELDS`. Rebuilt: host/test.sh all passed, same status field names, gdext builds.
- 43b: gdext binds every NHB_ map constant the Core mirrors (`NHB_CANSEE`…`NHB_SEEN`, `NHB_G_*`, `NHB_T_*` beside `NHB_COLS/ROWS`); a `-- parser` check reads them through `ClassDB` and compares them with `TileFlags`, `GlyphClass`, `TerrainKind` and `MapConstants.Cols/Rows` (a missing binding fails too). `TileFlags` gains `CouldSee = 2`, read by nothing yet. Mutations: `Lit = 5` and a dropped `NHB_T_LAVA` binding both turned the check red ("NHB_LIT 4 ≠ 5, NHB_T_LAVA not bound"). Gate: core 422, build 0/0, mesh, level, parser 27, menu, ring, smoke, restart green.
  Review: the check reads `NetHackBridgeClient.ClassName` (now internal, for tests) instead of retyping "NetHackBridge"; MapConstants.Cols/Rows point at NHB_COLS/ROWS; nhbridge.h says the map constants have a C# mirror checked by -- parser; the gdext comment names the real .cs path. Unmirrored by design: NHB_LS_* (the light's kind isn't sent), NHB_EV_*/NHB_BUC_* (sent as words), NHB_BL_* (no numeric C# mirror).
- 43c: bridge/nhbridge.h declares the fork's libnh entry points (nhmain, nh_request_save, extcmds_match, shim_callback_t, shim_graphics_set_callback) once, mirrors the window kinds, menu modes, menu item flag, CLICK_1 and ECM_* flags as `NHB_NHW_*`, `NHB_PICK_*`, `NHB_MENU_ITEMFLAGS_SELECTED`, `NHB_CLICK_1`, `NHB_ECM_*` (`_Static_assert`ed against the fork's; a wrong ECM value fails the build), and `nhb_decode_shim_args` decodes a callback's va_list into `nhb_shim_args` (iv/pv), reading shim_add_menu's identifier as the pointer it is. gdext and the host drop their extern blocks, constants and decoders; gdext's shim_add_menu case reads the decoded args; the host now reads that identifier as a pointer too (it reads no add_menu argument). Proof: bridge, host and gdext build; host/test.sh all passed; gate core, build, mesh, level, parser, menu, ring, smoke, restart, hub, sheet, spells, pickup, getpos, favs, door, text, phone green.
  Review: the decoder is `nhb_decode_shim_args` (like `nhb_decode_glyph`, beside it in nhbridge.c) with `NHB_SHIM_ARGS` for its capacity; nhbridge.h states the entry points' threads and lists the decoder as any-thread; gdext's add_menu case joins the else-if chain. `MenuHow` mirrors `NHB_PICK_*` (`NHB_PICK_ANY` added, asserted, bound, in the -- parser check). Rebuilt; host/test.sh, core, parser, menu, ring, smoke, restart, hub, pickup, text green.
