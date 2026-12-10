# 43 — Bridge: C and C# constants checked, shared shim plumbing

Status: ready-for-agent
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
