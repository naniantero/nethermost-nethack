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

/* Fill out[NHB_ROWS][NHB_COLS] with NHB_* flags. */
void nhb_fill_tiles(unsigned char *out);
/* Copy up to max active light sources; returns the total count. */
int nhb_get_lights(nhb_light *out, int max);
/* Hero position and dungeon depth. */
void nhb_hero(int *x, int *y, int *depth);

#ifdef __cplusplus
}
#endif
#endif
