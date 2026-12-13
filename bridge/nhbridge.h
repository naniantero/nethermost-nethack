/* C API the Godot GDExtension (or any host) uses to run the Core and read its
 * state. Core thread only (e.g. from the shim_cliparound /
 * shim_display_nhwindow callback), never concurrently, unless a function says
 * otherwise: nhb_mon_name, nhb_glyph_name, nhb_corpse_mon, nhb_buc_name,
 * nhb_condition_names, nhb_status_key and nhb_decode_shim_args read only
 * tables or their arguments and are safe from another thread. */
#ifndef NHBRIDGE_H
#define NHBRIDGE_H
#include <stdarg.h>
#ifdef __cplusplus
extern "C" {
#endif

/* The fork's libnh entry points (sys/libnh/README.md), which a host calls:
 * shim_graphics_set_callback before nhmain; nhmain runs on, and becomes, the
 * Core thread; nh_request_save Core thread only (libnhmain.c). */
int nhmain(int argc, char *argv[]);
void nh_request_save(void);
int extcmds_match(const char *findstr, int ecmflags, int **matchlist);
typedef void (*shim_callback_t)(const char *name, void *ret_ptr, const char *fmt, ...);
void shim_graphics_set_callback(shim_callback_t cb);

/* The fork's window kinds, menu modes, menu item flag, click and
 * extcmds_match flags a host reads (include/wintype.h, include/func_tab.h);
 * nhbridge.c checks them against the fork's. */
enum { NHB_NHW_MAP = 3, NHB_NHW_MENU = 4, NHB_NHW_TEXT = 5 };
enum { NHB_PICK_NONE = 0, NHB_PICK_ONE = 1, NHB_PICK_ANY = 2 };
enum { NHB_MENU_ITEMFLAGS_SELECTED = 1 };
enum { NHB_CLICK_1 = 1 };
enum { NHB_ECM_IGNOREAC = 0x01, /* match commands without AUTOCOMPLETE too */
       NHB_ECM_EXACTMATCH = 0x02 };
/* The longest answer a getlin buffer (BUFSZ) holds, its 0 aside. */
enum { NHB_GETLIN_MAX = 255 };

/* One shim callback's arguments, in the order its format lists them after the
 * return type (fmt[0]): pointers ('s', 'p') into pv, the others but 'v' into
 * iv; past NHB_SHIM_ARGS of a kind they wrap. shim_add_menu's identifier, which its format
 * calls an int, is read as the pointer it is: pv[1]. Any thread. */
enum { NHB_SHIM_ARGS = 8 };
typedef struct { int iv[NHB_SHIM_ARGS]; void *pv[NHB_SHIM_ARGS]; } nhb_shim_args;
void nhb_decode_shim_args(const char *name, const char *fmt, va_list ap,
                        nhb_shim_args *out);

/* The map constants below (size, tile flags, NHB_TRAP_*, NHB_T_*, NHB_G_*) are mirrored in
 * dotnet/NetHack3D.Core/MapConstants.cs, NHB_PICK_* (above) in Snapshot.cs'
 * MenuHow; gdext binds them and -- parser checks they match. */
enum { NHB_COLS = 80, NHB_ROWS = 21 };

/* per-tile flags */
enum {
    NHB_CANSEE   = 1 << 0, /* hero sees this tile right now */
    NHB_COULDSEE = 1 << 1, /* clear line of sight (may be dark) */
    NHB_LIT      = 1 << 2, /* tile is lit (lit room etc.) */
    NHB_SEEN     = 1 << 3, /* hero has seen it before (remembered) */
    NHB_IN_PIT   = 1 << 4  /* the hero or a monster here is down in a pit */
};

/* trap types (include/trap.h) the 3D view draws as a block; nhb_trap_type
 * gives every trap its trap.h number. A pit is terrain (NHB_T_PIT). */
enum { NHB_TRAP_ROLLING_BOULDER = 7, NHB_TRAP_SLEEPING_GAS = 8 };

/* light source kinds, mirrors LS_OBJECT / LS_MONSTER in light.c */
enum { NHB_LS_OBJECT = 0, NHB_LS_MONSTER = 1 };

typedef struct {
    int x, y;
    int radius; /* NetHack light radius in tiles */
    int kind;   /* NHB_LS_* */
} nhb_light;

/* What a Glyph says about the terrain under it (block kind in the 3D view). */
enum {
    NHB_T_NONE = 0,   /* glyph says nothing about terrain (monster, object, effect) */
    NHB_T_STONE,      /* solid rock or unexplored */
    NHB_T_WALL,
    NHB_T_FLOOR,
    NHB_T_CORRIDOR,
    NHB_T_DOORWAY,    /* empty or broken door */
    NHB_T_DOOR_OPEN,
    NHB_T_DOOR_CLOSED,
    NHB_T_STAIRS_UP,
    NHB_T_STAIRS_DOWN,
    NHB_T_FEATURE,    /* altar, fountain, sink, throne, grave: floor plus a thing */
    NHB_T_TREE,
    NHB_T_BARS,
    NHB_T_WATER,
    NHB_T_LAVA,
    NHB_T_PIT         /* pit or spiked pit: a hole in the floor */
};

/* what kind of thing a Glyph shows */
enum {
    NHB_G_TERRAIN = 0, /* map feature (cmap), including traps */
    NHB_G_MONSTER,     /* monster, pet, ridden, detected, warning, invisible marker */
    NHB_G_OBJECT,      /* object, statue, corpse, boulder */
    NHB_G_EFFECT,      /* zap beam, explosion, swallow etc.: transient */
    NHB_G_UNEXPLORED
};

typedef struct {
    int glyph;
    int ch;      /* ttychar: the ASCII letter */
    int color;   /* NetHack colour 0..15 (CLR_*) */
    int gclass;  /* NHB_G_* */
    int terrain; /* NHB_T_* */
    int mon;     /* monster index (PM_*, mons[]) for a seen monster; -1 otherwise */
} nhb_glyph;

/* Monster species name for a mon index, or "" if out of range. Valid once
 * the Core has started (mons[] is filled by monst_globals_init). Any thread. */
const char *nhb_mon_name(int mon);

/* Name of what a glyph shows ("tame little dog", "staircase up", "dagger"),
 * written into buf (len bytes, NUL-terminated); "" for effects, unexplored,
 * nothing and out-of-range glyphs. Reads only tables the Core sets at game
 * start; no allocation, no shared buffer, so it is safe to call from another
 * thread while the Core runs (but not before a game has started). Returns buf. */
const char *nhb_glyph_name(int glyph, char *buf, int len);

/* Decode the glyph_info pointer the window port passes to print_glyph. */
void nhb_decode_glyph(const void *glyphinfo, nhb_glyph *out);
/* Terrain under a monster, object or effect at (x, y): the real ground where the
 * Hero sees the Tile (a pit the Hero knows of included), else the ground the
 * Hero remembers; NHB_T_NONE if neither. Core thread only. */
int nhb_terrain_under(int x, int y);

/* Menus. An add_menu identifier is an opaque `anything` of nhb_any_size()
 * bytes; all zero means the line is not selectable (a heading or text).
 * select_menu answers with a list from nhb_menu_alloc() (the Core frees it),
 * filled by nhb_menu_set(); count -1 means "all of them". */
int nhb_any_size(void);
void *nhb_menu_alloc(int n);
void nhb_menu_set(void *list, int i, const void *identifier, long count);

/* Fill out[NHB_ROWS][NHB_COLS] with NHB_* flags. Core thread only. */
void nhb_fill_tiles(unsigned char *out);
/* Copy up to max active light sources; returns the total count. */
int nhb_get_lights(nhb_light *out, int max);
/* Role code used for Quest level files, empty outside the Quest. */
const char *nhb_quest_role(void);

/* Hero position, dungeon depth and dungeon number (u.uz.dnum). */
void nhb_hero(int *x, int *y, int *depth, int *dnum);

/* Combat events (fork: nh_event in sys/libnh/libnhmain.c). Positions are
 * map Tiles; (fx, fy) is where the attack came from; mon is the species id
 * of the target (for KILL, the one that died; for HERO_*, the attacker, or -1
 * when the Hero can't see it). Monster events only when the Hero sees them. */
enum { NHB_EV_HIT = 1, NHB_EV_MISS, NHB_EV_KILL,
       NHB_EV_HERO_HIT, NHB_EV_HERO_MISS, NHB_EV_HERO_DIE };
typedef struct { int kind, x, y, fx, fy, mon; } nhb_event;
/* Copy up to max recorded events into out, empty the buffer; returns count. */
int nhb_drain_events(nhb_event *out, int max);

/* Monsters that were visible on the previous Snapshot on this Level and have
 * since moved out of sight (still alive on this Level). */
typedef struct { int fx, fy, tx, ty, mon; } nhb_vanish;
/* Compare current visible monsters against the previous call, write vanished
 * movers into out (up to max), and update the tracked set. Returns count. */
int nhb_drain_vanishes(nhb_vanish *out, int max);
/* Clear the tracked visible-monster set (call on new game). */
void nhb_reset_vanishes(void);
/* Hero hit points as the status line shows them (u.mh while polymorphed). */
void nhb_hp(int *hp, int *hpmax);
/* Species id of a corpse glyph, -1 for any other glyph. Any thread. */
int nhb_corpse_mon(int glyph);
/* Species id of a statue glyph, -1 for any other glyph. Any thread. */
int nhb_statue_mon(int glyph);
/* Trap type (include/trap.h, e.g. PIT 11) of a trap glyph, -1 for any other glyph. Any thread. */
int nhb_trap_type(int glyph);
/* The status line's fields, as include/botl.h numbers them (BL_*): how many
 * (MAXBLSTATS) and the conditions' field. nhbridge.c checks both against the
 * fork's. */
enum { NHB_BL_FIELDS = 27, NHB_BL_CONDITION = 22 };
/* A status field's Snapshot key ("hp", "time"…) by BL_* index; "" out of
 * range. Any thread. */
const char *nhb_status_key(int fld);
/* Text of a status_update field: for BL_CONDITION the names of the set
 * condition bits of *(long *)ptr, space-separated; else the field's string
 * with colour codes decoded, in the field's format as tty shows it ("HP:16",
 * "(16)", "St:17"); "" for a field the Core doesn't show. Written into buf
 * (len bytes); returns buf. */
const char *nhb_status_text(int fld, const void *ptr, char *buf, int len);
/* The Hero's inventory, for the HUD. BUC only when the Hero knows it. */
enum { NHB_BUC_UNKNOWN = 0, NHB_BUC_BLESSED, NHB_BUC_UNCURSED, NHB_BUC_CURSED };
typedef struct {
    int letter;      /* invlet */
    int oclass_sym;  /* class symbol: ')' '[' '!' ... */
    int glyph, ch, color; /* the Glyph the map would show for it */
    long quan;
    int buc;         /* NHB_BUC_* */
    const char *slot; /* static: "weapon", "offhand", "alt_weapon", "quiver",
                         "helmet", "cloak", "body", "shirt", "gloves", "boots",
                         "amulet", "ring_left", "ring_right", "eyewear"; "" */
    char name[256];  /* doname(): "a +1 long sword (weapon in hand)" */
} nhb_item;
/* Copy up to max inventory items in order; returns the number copied.
 * Calls doname(): Core thread only. */
int nhb_inventory(nhb_item *out, int max);
/* What lies on the Hero's own Tile, as ':' would show it (by sight, or by feel
 * when Blind and the floor is in reach): up to max objects into out (returns how
 * many), every object counted in *total, and the dungeon feature there
 * ("staircase down", "fountain", "altar to Tyr (lawful)") into feature, "" for
 * none. Nothing while Blind out of reach of the floor, Underwater or engulfed.
 * Calls doname(): Core thread only. */
int nhb_here(nhb_item *out, int max, int *total, char *feature, int flen);
/* Name of a BUC value: "", "blessed", "uncursed", "cursed". Any thread. */
const char *nhb_buc_name(int buc);

/* Spells the Hero knows, as the spell menu (+) lists them. */
typedef struct {
    int letter, level, pw, fail; /* fail: 0..100 percent */
    const char *name;            /* static */
    const char *school;          /* static: "attack", "healing", "divination",
                                    "enchantment", "clerical", "escape", "matter" */
    char retention[24];          /* "100%", "51%-75%", "(gone)" */
} nhb_spell;
/* Spells the Hero can know at once: one per letter, a-z then A-Z. */
enum { NHB_MAX_SPELLS = 52 };
/* Copy up to max known spells in menu order; returns the number copied. */
int nhb_spells(nhb_spell *out, int max);
/* The extended (#) commands the Hero can type now, in the Core's order:
 * no internal or unavailable ones, wizard-mode ones only in wizard mode,
 * none of one character ("#", "?"). Strings are the Core's constant data.
 * Returns the number copied. Core thread only (reads the wizard flag). */
typedef struct { const char *name, *desc; } nhb_ext_cmd;
int nhb_ext_commands(nhb_ext_cmd *out, int max);

/* Colour of a status_update colour argument: 0..15 (CLR_*), -1 for none
 * (NO_COLOR or out of range). The attribute byte is dropped. */
int nhb_status_color(int raw);
/* Names of the set condition bits as the status line shows them ("Blind",
 * "Stun", ...), in the Core's order. Up to max into out; returns count.
 * Any thread. */
int nhb_condition_names(long bits, const char **out, int max);

/* The Core waits in getpos() for a key or click: 1 with its cursor in x, y;
 * else 0. Core thread only. */
int nhb_getpos(int *x, int *y);

/* Test only: blind the Hero for turns turns. */
void nhb_test_blind(long turns);

/* Pin the Core's RNG seed and clock so the same seed plays the same game
 * (the clock is a fixed daytime date: no night, moon or Friday-13th luck
 * changes). 0 = off (both). Host thread, before nhmain. */
void nhb_set_seed(unsigned long seed);

/* Turn wizard mode (playmode:debug) off for the rest of this game: a game
 * set up with wizard commands then plays as an ordinary one (no "Die?", no
 * wizard questions or commands, an ordinary end). Host thread, while the
 * Core waits for input. */
void nhb_end_debug(void);

#ifdef __cplusplus
}
#endif
#endif
