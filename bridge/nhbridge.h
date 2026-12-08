/* C API the Godot GDExtension (or any host) uses to read NetHack's own light and
 * vision state. Call only from the NetHack thread (e.g. from the
 * shim_cliparound / shim_display_nhwindow callback), never concurrently. */
#ifndef NHBRIDGE_H
#define NHBRIDGE_H
#ifdef __cplusplus
extern "C" {
#endif

enum { NHB_COLS = 80, NHB_ROWS = 21 };

/* per-tile flags */
enum {
    NHB_CANSEE   = 1 << 0, /* hero sees this tile right now */
    NHB_COULDSEE = 1 << 1, /* clear line of sight (may be dark) */
    NHB_LIT      = 1 << 2, /* tile is lit (lit room etc.) */
    NHB_SEEN     = 1 << 3  /* hero has seen it before (remembered) */
};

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
    NHB_T_LAVA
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
 * the Core has started (mons[] is filled by monst_globals_init). */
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
 * Hero sees the Tile, else the ground the Hero remembers; NHB_T_NONE if neither. */
int nhb_terrain_under(int x, int y);

/* Menus. An add_menu identifier is an opaque `anything` of nhb_any_size()
 * bytes; all zero means the line is not selectable (a heading or text).
 * select_menu answers with a list from nhb_menu_alloc() (the Core frees it),
 * filled by nhb_menu_set(); count -1 means "all of them". */
int nhb_any_size(void);
void *nhb_menu_alloc(int n);
void nhb_menu_set(void *list, int i, const void *identifier, long count);

/* Fill out[NHB_ROWS][NHB_COLS] with NHB_* flags. */
void nhb_fill_tiles(unsigned char *out);
/* Copy up to max active light sources; returns the total count. */
int nhb_get_lights(nhb_light *out, int max);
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
/* Species id of a corpse glyph, -1 for any other glyph. */
int nhb_corpse_mon(int glyph);
/* Text of a status_update field: for BL_CONDITION the names of the set
 * condition bits of *(long *)ptr, space-separated; else the field's string
 * with colour codes decoded, in the field's format as tty shows it ("HP:16",
 * "(16)", "St:17"); "" for a field the Core doesn't show. Written into buf
 * (len bytes); returns buf. */
const char *nhb_status_text(int fld, const void *ptr, char *buf, int len);
/* Test only: blind the Hero for turns turns. */
void nhb_test_blind(long turns);

#ifdef __cplusplus
}
#endif
#endif
