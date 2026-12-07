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

void nhb_hero(int *x, int *y, int *depth_out)
{
    *x = u.ux;
    *y = u.uy;
    *depth_out = depth(&u.uz);
}
