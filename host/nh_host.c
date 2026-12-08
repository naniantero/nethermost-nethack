/*
 * Headless host for libnh.a: proves the NetHack window-port shim protocol
 * and the in-process lifecycle (ADR 0002) before any Godot code exists.
 *
 * Runs nhmain() on a worker thread, once per game script. The shim calls our
 * callback for every window-port function. We mirror print_glyph into an
 * 80x21 grid and feed the script's keys through nh_poskey.
 *
 * Usage: nh_host <runtime-dir> [script ...]   one script per game, in order.
 * A script is keys, plus two tokens that also print the hero's light state:
 *   @Q  quit the game (#quit)      @S  Background save (nh_request_save)
 * and two that don't:
 *   @G<text>;  answer the next getlin with <text>
 *   @B         blind the Hero (nhb_test_blind(200))
 * A script that runs out of keys quits. Each input wait prints the combat
 * events the Core recorded since the last one ("event kind=... at=...").
 * Env NH_HOST_WIZARD=1 starts in wizard mode (-D; sysconf WIZARDS must allow);
 * NH_HOST_ROLE sets the role, NH_HOST_OPTIONS appends options. Each @Q/@S also
 * prints what the HUD reads: "invent ...", "spell ..." lines.
 *
 * Callback format string (see third_party/NetHack/sys/libnh/README.md):
 *   first char = return type, rest = args, all read from va_list:
 *   i,c,b,0,1,2 -> int (promoted), s,p -> pointer.
 */
#include <pthread.h>
#include <unistd.h>
#include <stdarg.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include "../bridge/nhbridge.h"

int nhmain(int argc, char *argv[]);
void nh_request_save(void);
int extcmds_match(const char *findstr, int ecmflags, int **matchlist);
#define ECM_EXACTMATCH 0x02 /* include/func_tab.h */
typedef void (*shim_callback_t)(const char *name, void *ret_ptr,
                                const char *fmt, ...);
void shim_graphics_set_callback(shim_callback_t cb);

#define COLNO 80
#define ROWNO 21

/* Prefix of glyph_info (include/wintype.h): glyph, ttychar, framecolor, ... */
typedef struct { int glyph; int ttychar; uint32_t framecolor; } glyph_prefix;

static char g_map[ROWNO][COLNO + 1];
static int g_events, g_glyphs, g_next_win = 1;
static int g_wintype[64]; /* winid -> NHW_* (1 msg, 2 status, 3 map, 4 menu, 5 text) */
static const char *g_keys = "";
static size_t g_key_pos;
static int g_verbose;
static int g_quitting; /* '#' sent; answer get_ext_cmd with "quit" */

static void dump_light(void)
{
    static unsigned char t[NHB_ROWS * NHB_COLS];
    nhb_light L[16];
    int hx, hy, depth, dnum, n;

    nhb_fill_tiles(t);
    nhb_hero(&hx, &hy, &depth, &dnum);
    n = nhb_get_lights(L, 16);
    printf("hero=(%d,%d) depth=%d dnum=%d light_sources=%d\n", hx, hy, depth, dnum, n);
    for (int i = 0; i < n && i < 16; i++)
        printf("  light at (%d,%d) radius=%d kind=%d\n", L[i].x, L[i].y, L[i].radius, L[i].kind);
    puts("visibility: # see+lit  + see(dark)  - line-of-sight only  , remembered");
    for (int y = 0; y < NHB_ROWS; y++) {
        char row[NHB_COLS + 1];
        for (int x = 0; x < NHB_COLS; x++) {
            unsigned char f = t[y * NHB_COLS + x];
            row[x] = (f & NHB_CANSEE) ? ((f & NHB_LIT) ? '#' : '+')
                   : (f & NHB_COULDSEE) ? '-'
                   : (f & NHB_SEEN) ? ',' : ' ';
        }
        row[NHB_COLS] = 0;
        puts(row);
    }
}

/* status_update, per BL_* field (include/botl.h): the last call's values. */
#define BL_FIELDS 27
#define BL_CONDITION 22
static const char *const status_keys[BL_FIELDS] = {
    "title", "str", "dx", "co", "in", "wi", "ch", "align", "score", "cap", "gold",
    "ene", "enemax", "xp", "ac", "hd", "time", "hunger", "hp", "hpmax",
    "leveldesc", "exp", "condition", "weapon", "armor", "terrain", "vers"};
static struct { int set, chg, pct, color; char text[128]; } g_status[BL_FIELDS];
static long g_cond_bits;

/* What the HUD reads: inventory, spells, status details, conditions. */
static void dump_hud(void)
{
    static nhb_item items[64];
    int n = nhb_inventory(items, 64);

    for (int i = 0; i < n; i++) {
        const nhb_item *it = &items[i];
        printf("invent letter=%c class=%c qty=%ld buc=%s slot=%s ch=%c color=%d name=%s\n",
               it->letter, it->oclass_sym, it->quan,
               it->buc ? nhb_buc_name(it->buc) : "unknown",
               *it->slot ? it->slot : "-", it->ch, it->color, it->name);
    }
    static nhb_spell spells[52];
    n = nhb_spells(spells, 52);
    for (int i = 0; i < n; i++) /* name last: it has spaces */
        printf("spell letter=%c level=%d school=%s pw=%d fail=%d retention=%s name=%s\n",
               spells[i].letter, spells[i].level, spells[i].school, spells[i].pw,
               spells[i].fail, spells[i].retention, spells[i].name);
    for (int f = 0; f < BL_FIELDS; f++)
        if (g_status[f].set && f != BL_CONDITION)
            printf("status fld=%s text=%s color=%d percent=%d change=%d\n", status_keys[f],
                   g_status[f].text, nhb_status_color(g_status[f].color), g_status[f].pct,
                   g_status[f].chg);
    const char *conds[64];
    n = nhb_condition_names(g_cond_bits, conds, 64);
    printf("conditions=");
    for (int i = 0; i < n; i++)
        printf("%s%s", i ? " " : "", conds[i]);
    printf("\n");
    fflush(stdout);
}

static const char *event_kind(int k)
{
    static const char *names[] = {"?", "hit", "miss", "kill",
                                  "hero_hit", "hero_miss", "hero_die"};
    return (k >= 1 && k <= NHB_EV_HERO_DIE) ? names[k] : names[0];
}

static void dump_events(void)
{
    nhb_event ev[64];
    int n = nhb_drain_events(ev, 64);

    for (int i = 0; i < n; i++)
        printf("event kind=%s at=(%d,%d) from=(%d,%d) mon=%s\n",
               event_kind(ev[i].kind), ev[i].x, ev[i].y, ev[i].fx, ev[i].fy,
               ev[i].mon >= 0 ? nhb_mon_name(ev[i].mon) : "-");
    fflush(stdout);
}

static void host_cb(const char *name, void *ret, const char *fmt, ...)
{
    va_list ap;
    int iv[8] = {0};
    void *pv[8] = {0};
    int ni = 0, np = 0;
    char rt = fmt[0];

    va_start(ap, fmt);
    for (const char *f = fmt + 1; *f; f++) {
        if (*f == 's' || *f == 'p')
            pv[np++ & 7] = va_arg(ap, void *);
        else if (*f != 'v')
            iv[ni++ & 7] = va_arg(ap, int);
    }
    va_end(ap);
    g_events++;
    if (g_events > 2000000) { fprintf(stderr, "runaway event loop, abort\n"); _exit(2); }
    if (g_verbose)
        fprintf(stderr, "[evt] %s\n", name);

    if (!strcmp(name, "shim_print_glyph")) {
        /* args: win(i) x(1) y(1) glyphinfo(p) bkglyphinfo(p) */
        int x = iv[1], y = iv[2];
        const glyph_prefix *gi = pv[0];
        if (iv[0] >= 0 && iv[0] < 64 && g_wintype[iv[0]] == 3
            && x >= 0 && x < COLNO && y >= 0 && y < ROWNO && gi) {
            g_map[y][x] = (gi->ttychar >= 32 && gi->ttychar < 127)
                              ? (char) gi->ttychar : '?';
            g_glyphs++;
        }
    } else if (!strcmp(name, "shim_status_update")) {
        /* args: fld(i) ptr(p) chg(i) percent(i) color(i) colormasks(p) */
        int f = iv[0];
        if (f >= 0 && f < BL_FIELDS && pv[0]) {
            g_status[f].set = 1;
            g_status[f].chg = iv[1];
            g_status[f].pct = iv[2];
            g_status[f].color = iv[3];
            nhb_status_text(f, pv[0], g_status[f].text, sizeof g_status[f].text);
            if (f == BL_CONDITION)
                g_cond_bits = *(const long *) pv[0];
        }
    } else if (!strcmp(name, "shim_putstr")) {
        fprintf(stderr, "[msg] %s\n", (const char *) pv[0]);
    } else if (!strcmp(name, "shim_raw_print")) {
        fprintf(stderr, "[raw] %s\n", (const char *) pv[0]);
    } else if (!strcmp(name, "shim_clear_nhwindow")) {
        if (iv[0] >= 0 && iv[0] < 64 && g_wintype[iv[0]] == 3)
            for (int y = 0; y < ROWNO; y++)
                memset(g_map[y], ' ', COLNO);
    } else if (!strcmp(name, "shim_create_nhwindow")) {
        int id = g_next_win++;
        if (id < 64) g_wintype[id] = iv[0];
        *(int *) ret = id;
    } else if (!strcmp(name, "shim_nh_poskey") || !strcmp(name, "shim_nhgetch")) {
        int ch;
        char op = 'Q'; /* out of keys: quit */

        dump_events();
        while (g_keys[g_key_pos] == '@' && g_keys[g_key_pos + 1] == 'B') {
            nhb_test_blind(200);
            g_key_pos += 2;
        }
        ch = g_keys[g_key_pos] ? g_keys[g_key_pos++] : 0;
        if (ch == '@' && g_keys[g_key_pos])
            op = g_keys[g_key_pos++];
        if (!ch || ch == '@') {
            dump_light(); /* core state is still valid on this thread */
            dump_hud();
            if (op == 'S') {
                nh_request_save();
                ch = '\033'; /* the Core saves before the next command */
            } else {
                g_quitting = 1;
                ch = '#';
            }
        }
        *(int *) ret = ch;
        if (pv[0]) *(int16_t *) pv[0] = 0;
        if (pv[1]) *(int16_t *) pv[1] = 0;
        if (pv[2]) *(int *) pv[2] = 0;
    } else if (!strcmp(name, "shim_get_ext_cmd")) {
        int *m = NULL;
        *(int *) ret = (g_quitting && extcmds_match("quit", ECM_EXACTMATCH, &m) == 1)
                           ? m[0] : -1;
        g_quitting = 0;
    } else if (!strcmp(name, "shim_yn_function")) {
        const char *q = pv[0];
        char def = (char) iv[0];
        *(char *) ret = (q && strstr(q, "Really quit")) ? 'y' : (def ? def : 'y');
    } else if (!strcmp(name, "shim_select_menu")) {
        *(int *) ret = 0; /* nothing selected */
        if (pv[0]) *(void **) pv[0] = NULL;
    } else if (!strcmp(name, "shim_player_selection_or_tty")) {
        *(unsigned char *) ret = 1; /* role/race come from NETHACKOPTIONS */
    } else if (!strcmp(name, "shim_getlin")) {
        const char *q = pv[0];
        char *buf = pv[1];
        fprintf(stderr, "[getlin] %s\n", q ? q : "");
        if (buf && g_keys[g_key_pos] == '@' && g_keys[g_key_pos + 1] == 'G') {
            const char *t = g_keys + g_key_pos + 2, *end = strchr(t, ';');
            size_t n = end ? (size_t) (end - t) : strlen(t);
            if (n > 255) n = 255; /* getlin buffers are BUFSZ */
            memcpy(buf, t, n);
            buf[n] = 0;
            g_key_pos = (size_t) (t + n - g_keys) + (end ? 1 : 0);
        } else if (buf) { buf[0] = '\033'; buf[1] = 0; }
    } else if (!strcmp(name, "shim_get_color_string")) {
        *(char **) ret = "";
    } else if (!strcmp(name, "shim_getmsghistory")) {
        *(char **) ret = NULL;
    } else if (ret && rt != 'v') {
        memset(ret, 0, rt == 'c' || rt == 'b' ? 1 : rt == '2' ? 2 : sizeof(void *));
    }
}

static void *nh_thread(void *arg)
{
    char *argv[] = {"nethack", "-u", "Hero", "-D", NULL};
    int argc = getenv("NH_HOST_WIZARD") ? 4 : 3;
    if (argc == 3) argv[3] = NULL;
    *(int *) arg = nhmain(argc, argv);
    return NULL;
}

static void dump_state(void)
{
    printf("events=%d glyph_updates=%d keys_used=%zu\n", g_events, g_glyphs, g_key_pos);
    for (int y = 0; y < ROWNO; y++) {
        g_map[y][COLNO] = 0;
        puts(g_map[y]);
    }
    fflush(stdout);
}

int main(int argc, char **argv)
{
    const char *dir = argc > 1 ? argv[1] : "runtime";
    /* Wander a bit, then stop when the script runs out. */
    const char *default_script = "llllhhjjkk   ";
    g_verbose = getenv("NH_HOST_VERBOSE") != NULL;

    setenv("HACKDIR", dir, 1);
    setenv("NETHACKDIR", dir, 1);
    if (chdir(dir) != 0) { perror("chdir runtime"); return 1; }
    /* Env NH_HOST_ROLE picks another role (race and alignment then the
       role's first allowed); NH_HOST_OPTIONS appends options. */
    char opts[1024];
    const char *role = getenv("NH_HOST_ROLE"), *more = getenv("NH_HOST_OPTIONS");
    snprintf(opts, sizeof opts,
             "role:%s,race:human,gender:female,%s!autopickup,!tutorial,"
             "!legacy,!news,!mail%s%s",
             role ? role : "Valkyrie", role ? "" : "align:neutral,",
             more ? "," : "", more ? more : "");
    setenv("NETHACKOPTIONS", opts, 1);
    shim_graphics_set_callback(host_cb);

    int ngames = argc > 2 ? argc - 2 : 1;
    for (int game = 1; game <= ngames; game++) {
        g_keys = argc > 2 ? argv[game + 1] : default_script;
        g_key_pos = 0;
        g_events = g_glyphs = 0;
        g_next_win = 1;
        memset(g_status, 0, sizeof g_status);
        g_cond_bits = 0;
        memset(g_wintype, 0, sizeof g_wintype);
        for (int y = 0; y < ROWNO; y++)
            memset(g_map[y], ' ', COLNO);

        int status = -1;
        pthread_t th;
        pthread_create(&th, NULL, nh_thread, &status);
        pthread_join(th, NULL);
        dump_state();
        printf("game %d ended status=%d\n", game, status);
        fflush(stdout);
    }
    return 0;
}
