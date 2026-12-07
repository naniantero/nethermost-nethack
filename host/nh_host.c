/*
 * Headless host for libnh.a: proves the NetHack window-port shim protocol
 * before any Unreal code exists.
 *
 * Runs nhmain() on a worker thread. The shim calls our callback for every
 * window-port function. We mirror print_glyph into an 80x21 grid, feed a
 * scripted key sequence through nh_poskey, then dump the grid.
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

static void dump_light(void)
{
    static unsigned char t[NHB_ROWS * NHB_COLS];
    nhb_light L[16];
    int hx, hy, depth, n;

    nhb_fill_tiles(t);
    nhb_hero(&hx, &hy, &depth);
    n = nhb_get_lights(L, 16);
    printf("hero=(%d,%d) depth=%d light_sources=%d\n", hx, hy, depth, n);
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
    if (g_events > 2000000) { fprintf(stderr, "runaway event loop, abort\n"); exit(2); }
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
        int ch = g_keys[g_key_pos] ? g_keys[g_key_pos++] : 0;
        if (!ch) {
            dump_light(); /* core state is still valid on this thread */
            exit(0);      /* atexit() dumps the glyph map */
        }
        *(int *) ret = ch;
        if (pv[0]) *(int16_t *) pv[0] = 0;
        if (pv[1]) *(int16_t *) pv[1] = 0;
        if (pv[2]) *(int *) pv[2] = 0;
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
        char *buf = pv[1];
        if (buf) { buf[0] = '\033'; buf[1] = 0; }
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
    (void) arg;
    char *argv[] = {"nethack", "-u", "Hero", NULL};
    nhmain(3, argv);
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
    g_keys = argc > 2 ? argv[2] : "llllhhjjkk   ";
    g_verbose = getenv("NH_HOST_VERBOSE") != NULL;

    setenv("HACKDIR", dir, 1);
    setenv("NETHACKDIR", dir, 1);
    if (chdir(dir) != 0) { perror("chdir runtime"); return 1; }
    setenv("NETHACKOPTIONS",
           "role:Valkyrie,race:human,gender:female,align:neutral,!autopickup,!tutorial,"
           "!legacy,!news,!mail", 1);
    for (int y = 0; y < ROWNO; y++)
        memset(g_map[y], ' ', COLNO);
    shim_graphics_set_callback(host_cb);

    atexit(dump_state); /* nhmain ends with exit(), not return */
    pthread_t th;
    pthread_create(&th, NULL, nh_thread, NULL);
    pthread_join(th, NULL);

    return 0;
}
