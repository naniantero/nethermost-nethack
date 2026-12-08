/* Reads NetHack core state. Must be compiled with the same defines and
 * include path as libnh.a (see bridge/build.sh). */
#include "hack.h"
#include "nhbridge.h"

void nhb_fill_tiles(unsigned char *out)
{
    int x, y;

    for (y = 0; y < NHB_ROWS; y++) {
        for (x = 0; x < NHB_COLS; x++) {
            unsigned char f = 0;
            if (isok(x, y)) {
                if (cansee(x, y))   f |= NHB_CANSEE;
                if (couldsee(x, y)) f |= NHB_COULDSEE;
                if (levl[x][y].lit) f |= NHB_LIT;
                if (levl[x][y].seenv) f |= NHB_SEEN;
            }
            out[y * NHB_COLS + x] = f;
        }
    }
}

int nhb_get_lights(nhb_light *out, int max)
{
    int n = 0;
    light_source *ls;

    for (ls = gl.light_base; ls; ls = ls->next) {
        if (n < max) {
            out[n].x = ls->x;
            out[n].y = ls->y;
            out[n].radius = ls->range;
            out[n].kind = (ls->type == LS_MONSTER) ? NHB_LS_MONSTER : NHB_LS_OBJECT;
        }
        n++;
    }
    return n;
}

void nhb_hero(int *x, int *y, int *depth_out, int *dnum)
{
    *x = u.ux;
    *y = u.uy;
    *depth_out = depth(&u.uz);
    *dnum = u.uz.dnum;
}

static int cmap_terrain(int idx)
{
    if (idx == S_stone) return NHB_T_STONE;
    if (idx >= S_vwall && idx <= S_trwall) return NHB_T_WALL;
    switch (idx) {
    case S_ndoor: return NHB_T_DOORWAY;
    case S_vodoor: case S_hodoor: return NHB_T_DOOR_OPEN;
    case S_vcdoor: case S_hcdoor: return NHB_T_DOOR_CLOSED;
    case S_bars: return NHB_T_BARS;
    case S_tree: return NHB_T_TREE;
    case S_corr: case S_litcorr: case S_engrcorr: return NHB_T_CORRIDOR;
    case S_upstair: case S_upladder: case S_brupstair: case S_brupladder:
        return NHB_T_STAIRS_UP;
    case S_dnstair: case S_dnladder: case S_brdnstair: case S_brdnladder:
        return NHB_T_STAIRS_DOWN;
    case S_altar: case S_grave: case S_throne: case S_sink: case S_fountain:
        return NHB_T_FEATURE;
    case S_pool: case S_water: return NHB_T_WATER;
    case S_lava: case S_lavawall: return NHB_T_LAVA;
    case S_vcdbridge: case S_hcdbridge: return NHB_T_WALL; /* raised drawbridge */
    default: return NHB_T_FLOOR; /* room, ice, air, cloud, lowered bridge, traps */
    }
}

/* Terrain of a map glyph, or NHB_T_NONE when it shows no ground. */
static int glyph_terrain(int g)
{
    int idx;

    if (!glyph_is_cmap(g))
        return NHB_T_NONE;
    idx = glyph_to_cmap(g);
    return (idx <= S_water || glyph_is_trap(g)) ? cmap_terrain(idx) : NHB_T_NONE;
}

int nhb_terrain_under(int x, int y)
{
    if (!isok(x, y))
        return NHB_T_NONE;
    return glyph_terrain(cansee(x, y) ? back_to_glyph(x, y) : levl[x][y].glyph);
}

void nhb_decode_glyph(const void *glyphinfo, nhb_glyph *out)
{
    const glyph_info *gi = (const glyph_info *) glyphinfo;
    int g = gi->glyph;

    out->glyph = g;
    out->ch = gi->ttychar;
    out->color = gi->gm.sym.color;
    out->terrain = NHB_T_NONE;
    out->mon = -1;
    if (g == GLYPH_UNEXPLORED || g == GLYPH_NOTHING) {
        out->gclass = NHB_G_UNEXPLORED;
        out->terrain = NHB_T_STONE;
    } else if (glyph_is_cmap(g)) {
        int idx = glyph_to_cmap(g);
        out->gclass = (idx <= S_water || glyph_is_trap(g)) ? NHB_G_TERRAIN
                                                            : NHB_G_EFFECT;
        if (out->gclass == NHB_G_TERRAIN)
            out->terrain = cmap_terrain(idx);
    } else if (glyph_is_object(g)) {
        out->gclass = NHB_G_OBJECT;
    } else if (glyph_is_monster(g) || glyph_is_invisible(g) || glyph_is_warning(g)) {
        out->gclass = NHB_G_MONSTER;
        if (glyph_is_monster(g))
            out->mon = glyph_to_mon(g);
    } else {
        out->gclass = NHB_G_EFFECT;
    }
}

int nhb_any_size(void)
{
    return (int) sizeof(anything);
}

void *nhb_menu_alloc(int n)
{
    return alloc((unsigned) (n * sizeof(menu_item)));
}

void nhb_menu_set(void *list, int i, const void *identifier, long count)
{
    menu_item *m = (menu_item *) list + i;

    memcpy(&m->item, identifier, sizeof(anything));
    m->count = count;
    m->itemflags = MENU_ITEMFLAGS_NONE;
}

const char *nhb_mon_name(int mon)
{
    return (mon >= LOW_PM && mon < NUMMONS) ? mons[mon].pmnames[NEUTRAL] : "";
}

const char *nhb_glyph_name(int glyph, char *buf, int len)
{
    const char *s = "", *pre = "", *post = "";
    int mon, otyp;

    if (!buf || len <= 0)
        return buf;
    if (glyph < 0 || glyph >= MAX_GLYPH) {
        /* out of range: nameless */
    } else if (glyph_is_pet(glyph)) {
        pre = "tame ";
        s = nhb_mon_name(glyph_to_mon(glyph));
    } else if (glyph_is_monster(glyph)) {
        s = nhb_mon_name(glyph_to_mon(glyph));
    } else if (glyph_is_invisible(glyph)) {
        s = "unseen creature";
    } else if (glyph_is_warning(glyph)) {
        s = "warning";
    } else if (glyph_is_body(glyph)) {
        s = nhb_mon_name(glyph_to_body_corpsenm(glyph));
        if (*s)
            post = " corpse";
    } else if (glyph_is_statue(glyph)) {
        mon = glyph_to_statue_corpsenm(glyph);
        s = nhb_mon_name(mon);
        if (*s)
            pre = strchr("aeiouAEIOU", *s) ? "statue of an " : "statue of a ";
    } else if (glyph_is_object(glyph)) {
        otyp = glyph_to_obj(glyph);
        if (otyp >= 0 && otyp < NUM_OBJECTS) {
            s = OBJ_DESCR(objects[otyp]);
            if (!s)
                s = OBJ_NAME(objects[otyp]);
            if (!s)
                s = "";
        }
    } else if (glyph_is_cmap(glyph)) {
        int idx = glyph_to_cmap(glyph);
        if (idx <= S_water || glyph_is_trap(glyph))
            s = defsyms[idx].explanation;
    }
    snprintf(buf, (size_t) len, "%s%s%s", pre, s, post);
    return buf;
}

_Static_assert(NHB_EV_HIT == NHEV_HIT && NHB_EV_MISS == NHEV_MISS
               && NHB_EV_KILL == NHEV_KILL && NHB_EV_HERO_HIT == NHEV_HERO_HIT
               && NHB_EV_HERO_MISS == NHEV_HERO_MISS
               && NHB_EV_HERO_DIE == NHEV_HERO_DIE,
               "nhb event kinds mirror the fork's");
_Static_assert(sizeof(nhb_event) == sizeof(struct nh_combat_event),
               "nhb_event mirrors nh_combat_event");

int nhb_drain_events(nhb_event *out, int max)
{
    return nh_events_drain((struct nh_combat_event *) out, max);
}

enum { MAX_TRACKED_MONS = 128 };
static struct {
    unsigned id;
    int x, y, mon;
} prev_seen[MAX_TRACKED_MONS];
static int prev_seen_n = 0;
static int prev_seen_valid = 0;
static int prev_dnum = 0, prev_dlevel = 0;

void nhb_reset_vanishes(void)
{
    prev_seen_n = 0;
    prev_seen_valid = 0;
}

int nhb_drain_vanishes(nhb_vanish *out, int max)
{
    int n = 0;
    struct monst *mtmp;

    if (prev_seen_valid && prev_dnum == u.uz.dnum && prev_dlevel == u.uz.dlevel) {
        int i;
        for (i = 0; i < prev_seen_n && n < max; i++) {
            for (mtmp = fmon; mtmp; mtmp = mtmp->nmon) {
                if (mtmp->m_id != prev_seen[i].id)
                    continue;
                if (!DEADMONSTER(mtmp) && isok(mtmp->mx, mtmp->my)
                    && !canseemon(mtmp)
                    && (mtmp->mx != prev_seen[i].x || mtmp->my != prev_seen[i].y)) {
                    out[n].fx = prev_seen[i].x;
                    out[n].fy = prev_seen[i].y;
                    out[n].tx = mtmp->mx;
                    out[n].ty = mtmp->my;
                    out[n].mon = prev_seen[i].mon;
                    n++;
                }
                break;
            }
        }
    }

    prev_seen_n = 0;
    for (mtmp = fmon; mtmp && prev_seen_n < MAX_TRACKED_MONS; mtmp = mtmp->nmon) {
        if (!DEADMONSTER(mtmp) && isok(mtmp->mx, mtmp->my) && canseemon(mtmp)) {
            prev_seen[prev_seen_n].id = mtmp->m_id;
            prev_seen[prev_seen_n].x = mtmp->mx;
            prev_seen[prev_seen_n].y = mtmp->my;
            prev_seen[prev_seen_n].mon = mtmp->mnum;
            prev_seen_n++;
        }
    }
    prev_dnum = u.uz.dnum;
    prev_dlevel = u.uz.dlevel;
    prev_seen_valid = 1;
    return n;
}

void nhb_hp(int *hp, int *hpmax)
{
    *hp = Upolyd ? u.mh : u.uhp;
    *hpmax = Upolyd ? u.mhmax : u.uhpmax;
}

int nhb_corpse_mon(int glyph)
{
    if (glyph < 0 || glyph >= MAX_GLYPH || !glyph_is_body(glyph))
        return -1;
    return glyph_to_body_corpsenm(glyph);
}

/* src/windows.c: each field's format and whether it is shown, as
   genl_status_enablefield (the shim's) recorded them. */
extern const char *status_fieldfmt[MAXBLSTATS];
extern boolean status_activefields[MAXBLSTATS];

/* The value in its field's format (" HP:%s" -> "HP:16"), leading blanks
   dropped. Only "%s" is substituted: the format never reaches printf. */
static void status_in_format(int fld, char *buf, int len)
{
    const char *f = status_fieldfmt[fld], *at;
    char val[BUFSZ];

    if (!*buf || !f || !(at = strstr(f, "%s")))
        return;
    snprintf(val, sizeof val, "%s", buf);
    snprintf(buf, (size_t) len, "%.*s%s%s", (int) (at - f), f, val, at + 2);
    while (*buf == ' ')
        memmove(buf, buf + 1, strlen(buf));
}

const char *nhb_status_text(int fld, const void *ptr, char *buf, int len)
{
    if (!buf || len <= 0)
        return buf;
    buf[0] = 0;
    if (!ptr || fld < 0 || fld >= MAXBLSTATS || !status_activefields[fld])
        return buf;
    if (fld == BL_CONDITION) {
        long bits = *(const long *) ptr;
        size_t used = 0;
        int i;

        for (i = 0; i < CONDITION_COUNT; i++) {
            if (!(bits & conditions[i].mask))
                continue;
            used += (size_t) snprintf(buf + used, (size_t) len - used, "%s%s",
                                      used ? " " : "", conditions[i].text[0]);
            if (used >= (size_t) len - 1)
                break;
        }
    } else {
        char tmp[BUFSZ];

        decode_mixed(tmp, (const char *) ptr);
        snprintf(buf, (size_t) len, "%s", tmp);
        status_in_format(fld, buf, len);
    }
    return buf;
}

void nhb_test_blind(long turns)
{
    make_blinded(turns, FALSE);
}
