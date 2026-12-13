/* Reads NetHack core state. Must be compiled with the same defines and
 * include path as libnh.a (see bridge/build.sh). */
#include <time.h>
#include "hack.h"
#include "nhbridge.h"
#include "func_tab.h"

/* The fork's pins (sys/libnh/libnhmain.c, src/calendar.c); 0 = off. */
extern unsigned long libnh_fixed_seed;
extern time_t libnh_fixed_now;

/* A pit at (x, y); with seen, only one the Hero knows of. */
static boolean pit_at(int x, int y, boolean seen)
{
    struct trap *t = t_at(x, y);

    return t && is_pit(t->ttyp) && (!seen || t->tseen);
}

/* NHB_IN_PIT where the Hero or a monster the Hero can spot is down in a pit
   (not one flying or levitating over it, nor one that has climbed out). */
static void in_pit_flags(unsigned char *out)
{
    struct monst *mtmp;

    if (u.utrap && u.utraptype == TT_PIT && isok(u.ux, u.uy))
        out[u.uy * NHB_COLS + u.ux] |= NHB_IN_PIT;
    for (mtmp = fmon; mtmp; mtmp = mtmp->nmon) {
        if (!DEADMONSTER(mtmp) && mtmp->mtrapped && canspotmon(mtmp)
            && isok(mtmp->mx, mtmp->my) && pit_at(mtmp->mx, mtmp->my, FALSE))
            out[mtmp->my * NHB_COLS + mtmp->mx] |= NHB_IN_PIT;
    }
}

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
    in_pit_flags(out);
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

int nhb_getpos(int *x, int *y)
{
    /* readchar_poskey() sets this for getpos's own keys; readchar resets it */
    if (program_state.input_state != getposInp)
        return 0;
    *x = gg.getposx;
    *y = gg.getposy;
    return 1;
}

const char *nhb_quest_role(void)
{
    return In_quest(&u.uz) && gu.urole.filecode ? gu.urole.filecode : "";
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
    case S_pit: case S_spiked_pit: return NHB_T_PIT;
    default: return NHB_T_FLOOR; /* room, ice, air, cloud, lowered bridge, other traps */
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
    if (!cansee(x, y))
        return glyph_terrain(levl[x][y].glyph);
    /* back_to_glyph knows no traps: a pit the Hero has seen stays a pit */
    if (pit_at(x, y, TRUE))
        return NHB_T_PIT;
    return glyph_terrain(back_to_glyph(x, y));
}

_Static_assert(NHB_TRAP_ROLLING_BOULDER == ROLLING_BOULDER_TRAP && NHB_TRAP_SLEEPING_GAS == SLP_GAS_TRAP,
               "nhb trap numbers mirror include/trap.h");

_Static_assert(NHB_COLS == COLNO && NHB_ROWS == ROWNO,
               "nhb map size mirrors the fork's");
_Static_assert(NHB_GETLIN_MAX == BUFSZ - 1, "nhb getlin limit mirrors BUFSZ");
_Static_assert(NHB_NHW_MAP == NHW_MAP && NHB_NHW_MENU == NHW_MENU
               && NHB_NHW_TEXT == NHW_TEXT && NHB_PICK_NONE == PICK_NONE
               && NHB_PICK_ONE == PICK_ONE && NHB_PICK_ANY == PICK_ANY
               && NHB_MENU_ITEMFLAGS_SELECTED == MENU_ITEMFLAGS_SELECTED
               && NHB_CLICK_1 == CLICK_1 && NHB_ECM_IGNOREAC == ECM_IGNOREAC
               && NHB_ECM_EXACTMATCH == ECM_EXACTMATCH,
               "nhb window, menu, click and extcmd constants mirror the fork's");

void nhb_decode_shim_args(const char *name, const char *fmt, va_list ap,
                        nhb_shim_args *out)
{
    /* shim_add_menu's format "vipi00iisi": its third argument is a pointer */
    int ptr_at = !strcmp(name, "shim_add_menu") ? 2 : -1;
    int ni = 0, np = 0, at = 0;
    const char *f;

    memset(out, 0, sizeof *out);
    for (f = fmt + 1; *f; f++, at++) {
        if (*f == 's' || *f == 'p' || at == ptr_at)
            out->pv[np++ % NHB_SHIM_ARGS] = va_arg(ap, void *);
        else if (*f != 'v')
            out->iv[ni++ % NHB_SHIM_ARGS] = va_arg(ap, int);
    }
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

int nhb_statue_mon(int glyph)
{
    if (glyph < 0 || glyph >= MAX_GLYPH || !glyph_is_statue(glyph))
        return -1;
    return glyph_to_statue_corpsenm(glyph);
}

int nhb_trap_type(int glyph)
{
    if (glyph < 0 || glyph >= MAX_GLYPH || !glyph_is_trap(glyph))
        return -1;
    return glyph_to_trap(glyph);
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
    if (!ptr || fld < 0 || fld >= NHB_BL_FIELDS || !status_activefields[fld])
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

static const char *worn_slot(const struct obj *o)
{
    long m = o->owornmask;

    if (m & W_WEP) return "weapon";
    if (m & W_SWAPWEP) return u.twoweap ? "offhand" : "alt_weapon";
    if (m & W_ARMS) return "offhand";
    if (m & W_QUIVER) return "quiver";
    if (m & W_ARMH) return "helmet";
    if (m & W_ARMC) return "cloak";
    if (m & W_ARM) return "body";
    if (m & W_ARMU) return "shirt";
    if (m & W_ARMG) return "gloves";
    if (m & W_ARMF) return "boots";
    if (m & W_AMUL) return "amulet";
    if (m & W_RINGL) return "ring_left";
    if (m & W_RINGR) return "ring_right";
    if (m & W_TOOL) return "eyewear";
    return "";
}

const char *nhb_buc_name(int buc)
{
    static const char *names[] = {"", "blessed", "uncursed", "cursed"};
    return (buc >= 0 && buc <= NHB_BUC_CURSED) ? names[buc] : "";
}

static void fill_item(nhb_item *it, struct obj *o)
{
    glyph_info gli;

    it->letter = o->invlet;
    it->oclass_sym = (o->oclass >= 0 && o->oclass < MAXOCLASSES)
                         ? def_oc_syms[(int) o->oclass].sym : '?';
    it->glyph = obj_to_glyph(o, rn2_on_display_rng);
    map_glyphinfo(0, 0, it->glyph, 0, &gli);
    it->ch = gli.ttychar;
    it->color = gli.gm.sym.color;
    it->quan = o->quan;
    it->buc = !o->bknown ? NHB_BUC_UNKNOWN
              : o->blessed ? NHB_BUC_BLESSED
              : o->cursed ? NHB_BUC_CURSED : NHB_BUC_UNCURSED;
    it->slot = worn_slot(o);
    snprintf(it->name, sizeof it->name, "%s", doname(o));
}

int nhb_inventory(nhb_item *out, int max)
{
    int n = 0;
    struct obj *o;

    for (o = gi.invent; o && n < max; o = o->nobj)
        fill_item(&out[n++], o);
    return n;
}

int nhb_here(nhb_item *out, int max, int *total, char *feature, int flen)
{
    int n = 0;
    struct obj *o;
    struct trap *t;
    char fbuf[BUFSZ];
    const char *f;

    *total = 0;
    if (feature && flen > 0)
        feature[0] = '\0';
    /* What ':' would tell the Hero: by sight, or blind by feel where they can reach the floor. */
    if (!isok(u.ux, u.uy) || Underwater || u.uswallow)
        return 0;
    t = t_at(u.ux, u.uy); /* look_here's reach test: a pit's floor is in reach from inside it */
    if (Blind && !can_reach_floor(t && is_pit(t->ttyp)))
        return 0;
    f = dfeature_at(u.ux, u.uy, fbuf);
    if (f && feature && flen > 0)
        snprintf(feature, flen, "%s", f);
    for (o = svl.level.objects[u.ux][u.uy]; o; o = o->nexthere) {
        if (n < max)
            fill_item(&out[n++], o);
        (*total)++;
    }
    return n;
}

int nhb_spells(nhb_spell *out, int max)
{
    static const char *schools[] = {"attack", "healing", "divination",
                                    "enchantment", "clerical", "escape", "matter"};
    int i, n = 0;

    for (i = 0; i < MAXSPELL && spellid(i) != NO_SPELL && n < max; i++) {
        nhb_spell *sp = &out[n++];
        int skill = spell_skilltype(spellid(i));

        sp->letter = i < 26 ? 'a' + i : 'A' + i - 26;
        sp->level = svs.spl_book[i].sp_lev;
        sp->pw = SPELL_LEV_PW(sp->level);
        sp->fail = nh_spell_fail(i);
        sp->name = OBJ_NAME(objects[spellid(i)]);
        sp->school = (skill >= P_FIRST_SPELL && skill <= P_LAST_SPELL)
                         ? schools[skill - P_FIRST_SPELL] : "";
        char ret[BUFSZ];
        snprintf(sp->retention, sizeof sp->retention, "%s", nh_spell_retention(i, ret));
    }
    return n;
}

int nhb_status_color(int raw)
{
    int c = raw & 0x00FF; /* split_clridx() in botl.c */
    return (c == NO_COLOR || c >= CLR_MAX) ? -1 : c;
}

_Static_assert(NHB_BL_FIELDS == MAXBLSTATS && NHB_BL_CONDITION == BL_CONDITION,
               "nhb status fields mirror the fork's BL_*");

/* Named by the fork's own BL_*: a reorder can't mislabel a field. */
static const char *const status_keys[NHB_BL_FIELDS] = {
    [BL_TITLE] = "title", [BL_STR] = "str", [BL_DX] = "dx", [BL_CO] = "co",
    [BL_IN] = "in", [BL_WI] = "wi", [BL_CH] = "ch", [BL_ALIGN] = "align",
    [BL_SCORE] = "score", [BL_CAP] = "cap", [BL_GOLD] = "gold",
    [BL_ENE] = "ene", [BL_ENEMAX] = "enemax", [BL_XP] = "xp", [BL_AC] = "ac",
    [BL_HD] = "hd", [BL_TIME] = "time", [BL_HUNGER] = "hunger", [BL_HP] = "hp",
    [BL_HPMAX] = "hpmax", [BL_LEVELDESC] = "leveldesc", [BL_EXP] = "exp",
    [BL_CONDITION] = "condition", [BL_WEAPON] = "weapon", [BL_ARMOR] = "armor",
    [BL_TERRAIN] = "terrain", [BL_VERS] = "vers"};

const char *nhb_status_key(int fld)
{
    return fld >= 0 && fld < NHB_BL_FIELDS ? status_keys[fld] : "";
}

int nhb_condition_names(long bits, const char **out, int max)
{
    int i, n = 0;

    for (i = 0; i < CONDITION_COUNT && n < max; i++)
        if (bits & conditions[i].mask)
            out[n++] = conditions[i].text[0];
    return n;
}

/* Fixed local date for seeded runs: Tuesday 2026-03-10 12:00 (daytime, not
 * Friday 13th). Moon phase checked with the Core's phase_of_the_moon()
 * formula (src/calendar.c, tm_year 126, tm_yday 68) in a scratch program:
 * phase 5 (waning gibbous), neither 0 (new) nor 4 (full). */
static time_t fixed_date(void)
{
    struct tm t = {0};

    t.tm_year = 2026 - 1900;
    t.tm_mon = 2;
    t.tm_mday = 10;
    t.tm_hour = 12;
    t.tm_isdst = -1;
    return mktime(&t);
}

void nhb_set_seed(unsigned long seed)
{
    libnh_fixed_seed = seed;
    libnh_fixed_now = seed ? fixed_date() : 0;
}

void nhb_end_debug(void)
{
    flags.debug = FALSE;
}

void nhb_test_blind(long turns)
{
    make_blinded(turns, FALSE);
}

int nhb_ext_commands(nhb_ext_cmd *out, int max)
{
    int n = 0;
    struct ext_func_tab *ec;

    for (ec = extcmdlist; ec->ef_txt && n < max; ec++) {
        if (ec->flags & (INTERNALCMD | CMD_NOT_AVAILABLE))
            continue;
        if ((ec->flags & WIZMODECMD) && !wizard)
            continue;
        if (strlen(ec->ef_txt) < 2)
            continue;
        out[n].name = ec->ef_txt;
        out[n].desc = ec->ef_desc ? ec->ef_desc : "";
        n++;
    }
    return n;
}
