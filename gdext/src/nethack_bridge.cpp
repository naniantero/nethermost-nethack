// Core thread side and game thread side of the Bridge.
//
// The Core (libnh.a) calls core_cb() for every window-port function, on the
// Core thread. That thread keeps its own working copy of the Level and, each
// time the Core waits for input, publishes an immutable Snapshot under the
// mutex and blocks until the game thread queues a Command. The game thread
// (NetHackBridge::_process) picks the Snapshot up and emits it as a signal.
// Nothing on the game thread touches Core state.

#include "nethack_bridge.h"

#include <godot_cpp/core/class_db.hpp>
#include <godot_cpp/variant/packed_byte_array.hpp>
#include <godot_cpp/variant/packed_int32_array.hpp>
#include <godot_cpp/variant/packed_string_array.hpp>
#include <godot_cpp/variant/utility_functions.hpp>
#include <godot_cpp/variant/vector2i.hpp>
#include <godot_cpp/variant/vector3i.hpp>

#include <algorithm>
#include <condition_variable>
#include <cstdarg>
#include <cstdint>
#include <cstdlib>
#include <cstring>
#include <deque>
#include <mutex>
#include <string>
#include <sys/stat.h>
#include <thread>
#include <unistd.h>
#include <vector>

#include "nhbridge.h"

using namespace godot;

namespace {

constexpr int COLS = NHB_COLS, ROWS = NHB_ROWS, N = COLS * ROWS;
constexpr int MAX_WIN = 64;
constexpr int MAX_LIGHTS = 64;
constexpr int MAX_EVENTS = 64;
constexpr int MAX_ITEMS = 128, MAX_HERE = 8, MAX_CONDITIONS = 64, MAX_EXT_CMDS = 256;
constexpr size_t MAX_SNAPSHOTS = 256; // published and not yet taken; past it the oldest goes
// A text question the Core waits on (Snapshot "text_input").
enum InputKind { INPUT_NONE, INPUT_GETLIN, INPUT_EXT_CMD };
const char *const EVENT_KINDS[] = {"", "hit", "miss", "kill", "hero_hit", "hero_miss", "hero_die"};

// One line of a menu or text window. Not selectable: a heading or plain text.
struct MenuLine {
    std::string id; // the Core's `anything` identifier, raw bytes
    int letter = 0;
    std::string text;
    bool selectable = false, selected = false;
    int glyph_ch = 0, glyph_color = 0; // the item's Glyph; 0 for headings and text
    bool is_object = false;            // the line names an object (an item Menu line)
};

struct Snapshot {
    uint8_t terrain[N] = {};
    uint8_t flags[N] = {};
    uint8_t gclass[N] = {};
    uint8_t color[N] = {};
    int32_t ch[N] = {};
    int32_t mon[N] = {};
    int32_t glyph[N] = {}; // -1 = nothing printed
    std::vector<nhb_light> lights;
    int hero_x = 0, hero_y = 0, depth = 0, dnum = 0;
    int hp = 0, hp_max = 0;
    std::vector<nhb_event> events; // combat events since the last Snapshot
    std::vector<nhb_vanish> vanishes; // monsters that moved out of sight since last Snapshot
    std::string status[NHB_BL_FIELDS]; // status line fields, as the Core formats them
    // status_update's other arguments per field; color -1 = none
    int status_color[NHB_BL_FIELDS] = {}, status_percent[NHB_BL_FIELDS] = {}, status_change[NHB_BL_FIELDS] = {};
    long condition_bits = 0;
    std::vector<nhb_item> invent; // state, not events: the newest Snapshot wins
    std::vector<nhb_item> here;   // objects on the Hero's Tile (nhb_here)
    int here_total = 0;
    std::string quest_role;
    std::string here_feature;
    std::vector<nhb_spell> spells;
    std::vector<std::string> messages;
    std::string prompt;
    std::string choices; // a yn_function prompt's answer keys ("ynq"); hidden ones after ESC
    int menu_how = -1; // PICK_*; -1: no menu open
    std::string menu_prompt;
    std::vector<MenuLine> menu;
    bool step = false; // intermediate step during travel/run; Core is not waiting for input
    int input_kind = INPUT_NONE;
    std::string input_prompt;            // getlin's question
    std::vector<nhb_ext_cmd> ext_cmds;   // INPUT_EXT_CMD: what the Hero can type
    bool getpos = false;                 // the Core waits in getpos, its cursor at getpos_x/y
    int getpos_x = 0, getpos_y = 0;
};

struct Command {
    enum Kind { KEY, CLICK, SAVE, MENU, TEXT } kind;
    int key, x, y;
    std::vector<int> picks; // MENU: indexes of the chosen menu lines
    std::string text;       // TEXT: the answer to a getlin or get_ext_cmd
};

// A menu or text window the Core is filling in.
struct Window {
    bool used = false;
    int type = 0;
    std::string prompt;
    std::vector<MenuLine> lines;
    int next_letter = 0; // index into LETTERS for items the Core gave none
};
const char LETTERS[] = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";

// --- shared between threads, under mtx ---
std::mutex mtx;
std::condition_variable cmd_cv;
std::deque<Command> commands;
std::deque<Snapshot> published_queue;
bool game_running = false;
bool game_ended = false;
int game_status = 0;
std::thread core_thread;
// nhmain sets umask(0117) for the whole process. Godot then makes folders
// without the x bit (a later game can't open its save/), so the Core thread
// puts the host's umask back on its first callback, after nhmain's call.
mode_t host_umask = 022;
bool umask_restored = true;

// --- Core thread only ---
Snapshot work;
std::vector<std::string> pending_messages;
Window wins[MAX_WIN];
bool saving = false; // after a Background save, answer every prompt with ESC
int last_pub_x = -1, last_pub_y = -1, last_pub_depth = -1, last_pub_dnum = -1;

void reset_work() {
    work = Snapshot();
    for (int i = 0; i < N; i++) {
        work.terrain[i] = NHB_T_STONE;
        work.gclass[i] = NHB_G_UNEXPLORED;
        work.ch[i] = ' ';
        work.mon[i] = -1;
        work.glyph[i] = -1;
    }
    std::fill(work.status_color, work.status_color + NHB_BL_FIELDS, -1);
    pending_messages.clear();
    for (Window &w : wins)
        w = Window();
    saving = false;
    last_pub_x = last_pub_y = last_pub_depth = last_pub_dnum = -1;
    nhb_reset_vanishes();
}

// Called on the Core thread while the Core waits for input (is_step = false) or
// between steps of travel/run (is_step = true): Core state is valid.
void publish(const char *prompt, const char *choices = nullptr, bool is_step = false) {
    int hx = 0, hy = 0, depth = 0, dnum = 0;
    nhb_hero(&hx, &hy, &depth, &dnum);
    if (is_step) {
        bool moved = (hx != last_pub_x || hy != last_pub_y || depth != last_pub_depth || dnum != last_pub_dnum);
        if (!moved) {
            std::lock_guard<std::mutex> lk(mtx);
            bool same_pending = !published_queue.empty() && published_queue.back().step
                && published_queue.back().hero_x == hx && published_queue.back().hero_y == hy
                && published_queue.back().depth == depth && published_queue.back().dnum == dnum;
            if (!same_pending)
                return; // non-movement delay_output (zap, throw, etc.): ignore
        }
    }
    nhb_fill_tiles(work.flags);
    work.hero_x = hx;
    work.hero_y = hy;
    work.depth = depth;
    work.dnum = dnum;
    work.quest_role = nhb_quest_role();
    nhb_light buf[MAX_LIGHTS];
    int n = nhb_get_lights(buf, MAX_LIGHTS);
    work.lights.assign(buf, buf + (n < MAX_LIGHTS ? n : MAX_LIGHTS));
    nhb_hp(&work.hp, &work.hp_max);
    static nhb_item items[MAX_ITEMS]; // Core thread only
    work.invent.assign(items, items + nhb_inventory(items, MAX_ITEMS));
    static nhb_item here[MAX_HERE]; // Core thread only
    char feature[256];
    work.here.assign(here, here + nhb_here(here, MAX_HERE, &work.here_total, feature, sizeof feature));
    work.here_feature = feature;
    nhb_spell spells[NHB_MAX_SPELLS];
    work.spells.assign(spells, spells + nhb_spells(spells, NHB_MAX_SPELLS));
    nhb_event ev[MAX_EVENTS];
    int ne = nhb_drain_events(ev, MAX_EVENTS);
    nhb_vanish vn[MAX_EVENTS];
    int nv = nhb_drain_vanishes(vn, MAX_EVENTS);
    work.prompt = prompt ? prompt : "";
    work.choices = prompt && choices ? choices : "";
    work.step = is_step;
    work.getpos = !is_step && nhb_getpos(&work.getpos_x, &work.getpos_y);
    {
        std::lock_guard<std::mutex> lk(mtx);
        bool merge_back = !published_queue.empty() && published_queue.back().step
            && published_queue.back().hero_x == hx && published_queue.back().hero_y == hy
            && published_queue.back().depth == depth && published_queue.back().dnum == dnum;
        if (merge_back) {
            Snapshot &prev = published_queue.back();
            work.events = std::move(prev.events);
            work.events.insert(work.events.end(), ev, ev + ne);
            work.vanishes = std::move(prev.vanishes);
            work.vanishes.insert(work.vanishes.end(), vn, vn + nv);
            work.messages = std::move(prev.messages);
            work.messages.insert(work.messages.end(),
                                 std::make_move_iterator(pending_messages.begin()),
                                 std::make_move_iterator(pending_messages.end()));
            prev = work;
        } else {
            work.events.assign(ev, ev + ne);
            work.vanishes.assign(vn, vn + nv);
            work.messages = std::move(pending_messages);
            if (published_queue.size() >= MAX_SNAPSHOTS)
                published_queue.pop_front();
            published_queue.push_back(work);
        }
    }
    work.events.clear();
    work.vanishes.clear();
    work.messages.clear();
    pending_messages.clear();
    last_pub_x = hx;
    last_pub_y = hy;
    last_pub_depth = depth;
    last_pub_dnum = dnum;
}

// Block until the game thread queues a Command.
Command wait_command() {
    std::unique_lock<std::mutex> lk(mtx);
    cmd_cv.wait(lk, [] { return !commands.empty(); });
    Command c = commands.front();
    commands.pop_front();
    return c;
}

// One key for a prompt or a plain getch. Clicks are ignored here.
int wait_key(const char *prompt, const char *choices = nullptr) {
    publish(prompt, choices);
    for (;;) {
        Command c = wait_command();
        if (c.kind == Command::SAVE) {
            nh_request_save();
            saving = true;
            return '\033';
        }
        if (c.kind == Command::KEY)
            return c.key;
    }
}

// Publish a text question and block for its answer. True with the typed
// text; false for ESC or a Background save. Other keys and clicks are
// ignored while the question is open.
bool wait_text(int kind, const char *prompt, std::string &answer) {
    if (saving)
        return false;
    work.input_kind = kind;
    work.input_prompt = prompt ? prompt : "";
    if (kind == INPUT_EXT_CMD) {
        nhb_ext_cmd cmds[MAX_EXT_CMDS];
        work.ext_cmds.assign(cmds, cmds + nhb_ext_commands(cmds, MAX_EXT_CMDS));
    }
    publish(nullptr);
    bool ok = false;
    for (;;) {
        Command c = wait_command();
        if (c.kind == Command::SAVE) {
            nh_request_save();
            saving = true;
            break;
        }
        if (c.kind == Command::KEY && c.key == '\033')
            break;
        if (c.kind == Command::TEXT) {
            answer = c.text;
            ok = true;
            break;
        }
    }
    work.input_kind = INPUT_NONE;
    work.input_prompt.clear();
    work.ext_cmds.clear();
    return ok;
}

void on_print_glyph(int win, int x, int y, const void *gi) {
    if (win < 0 || win >= MAX_WIN || wins[win].type != NHB_NHW_MAP || !gi)
        return;
    if (x < 0 || x >= COLS || y < 0 || y >= ROWS)
        return;
    nhb_glyph g;
    nhb_decode_glyph(gi, &g);
    int i = y * COLS + x;
    work.ch[i] = g.ch;
    work.color[i] = (uint8_t)g.color;
    work.gclass[i] = (uint8_t)g.gclass;
    work.mon[i] = g.mon;
    work.glyph[i] = g.glyph;
    int t = g.terrain;
    if (t == NHB_T_NONE) {
        t = nhb_terrain_under(x, y); // the door under a monster may have changed
        if (t == NHB_T_STONE)
            t = NHB_T_NONE; // a monster in rock: the rule below
    }
    if (t != NHB_T_NONE)
        work.terrain[i] = (uint8_t)t;
    else if (work.terrain[i] == NHB_T_STONE && g.gclass != NHB_G_EFFECT)
        work.terrain[i] = NHB_T_FLOOR; // something stands here: ground under it
}

Window *menu_window(int win) {
    if (win < 0 || win >= MAX_WIN || !wins[win].used)
        return nullptr;
    int t = wins[win].type;
    return (t == NHB_NHW_MENU || t == NHB_NHW_TEXT) ? &wins[win] : nullptr;
}

void clear_window(Window &w) {
    w.prompt.clear();
    w.lines.clear();
    w.next_letter = 0;
}

void on_add_menu(int win, const void *gi, const void *id, int ch, int itemflags, const char *str) {
    Window *w = menu_window(win);
    if (!w)
        return;
    MenuLine l;
    int n = nhb_any_size();
    l.id.assign((const char *)id, id ? n : 0);
    l.selectable = id && l.id.find_first_not_of('\0') != std::string::npos;
    l.letter = ch;
    if (l.selectable && !ch && w->next_letter < (int)sizeof LETTERS - 1)
        l.letter = LETTERS[w->next_letter++];
    l.text = str ? str : "";
    l.selected = l.selectable && (itemflags & NHB_MENU_ITEMFLAGS_SELECTED);
    if (gi) {
        nhb_glyph g;
        nhb_decode_glyph(gi, &g);
        l.is_object = g.gclass == NHB_G_OBJECT;
        if (l.is_object) {
            l.glyph_ch = g.ch;
            l.glyph_color = g.color;
        }
    }
    w->lines.push_back(std::move(l));
}

// Show a window as a menu and block until the player answers. Returns the
// count chosen, 0 for none, -1 for cancelled; *out gets the Core's list.
int run_menu(int win, int how, void **out) {
    if (out)
        *out = nullptr;
    Window *w = menu_window(win);
    if (saving || !w)
        return -1;
    work.menu_how = how;
    work.menu_prompt = w->prompt;
    work.menu = w->lines;
    publish(nullptr);
    int result = -1;
    for (;;) {
        Command c = wait_command();
        if (c.kind == Command::SAVE) {
            nh_request_save();
            saving = true;
            break;
        }
        if (c.kind == Command::KEY && (c.key == '\033' || how == NHB_PICK_NONE)) {
            result = c.key == '\033' ? -1 : 0;
            break;
        }
        if (c.kind != Command::MENU)
            continue;
        std::vector<int> chosen;
        for (int i : c.picks)
            if (i >= 0 && i < (int)w->lines.size() && w->lines[i].selectable
                && std::find(chosen.begin(), chosen.end(), i) == chosen.end())
                chosen.push_back(i);
        if (how == NHB_PICK_NONE)
            chosen.clear();
        else if (how == NHB_PICK_ONE && chosen.size() > 1)
            chosen.resize(1);
        result = (int)chosen.size();
        if (result && out) {
            void *list = nhb_menu_alloc(result);
            for (int i = 0; i < result; i++)
                nhb_menu_set(list, i, w->lines[chosen[i]].id.data(), -1L);
            *out = list;
        }
        break;
    }
    work.menu_how = -1;
    work.menu_prompt.clear();
    work.menu.clear();
    return result;
}

void core_cb(const char *name, void *ret, const char *fmt, ...) {
    va_list ap;
    nhb_shim_args a;
    const int *iv = a.iv;
    void *const *pv = a.pv;
    char rt = fmt[0];

    if (!umask_restored) {
        umask(host_umask);
        umask_restored = true;
    }
    va_start(ap, fmt);
    nhb_decode_shim_args(name, fmt, ap, &a);
    va_end(ap);
    if (!std::strcmp(name, "shim_add_menu")) {
        // win, glyphinfo, identifier, ch, group accelerator, attr, colour, str, itemflags
        on_add_menu(iv[0], pv[0], pv[1], (unsigned char)iv[1], iv[5], (const char *)pv[2]);
    } else if (!std::strcmp(name, "shim_print_glyph")) {
        on_print_glyph(iv[0], iv[1], iv[2], pv[0]);
    } else if (!std::strcmp(name, "shim_status_update")) {
        int fld = iv[0]; // BL_FLUSH, BL_RESET (< 0) change nothing
        if (fld >= 0 && fld < NHB_BL_FIELDS) {
            char text[256];
            nhb_status_text(fld, pv[0], text, sizeof text);
            work.status[fld] = text;
            // format "vipiiip": fld, ptr, chg, percent, color, colormasks
            work.status_change[fld] = iv[1];
            work.status_percent[fld] = iv[2];
            work.status_color[fld] = nhb_status_color(iv[3]);
            if (fld == NHB_BL_CONDITION && pv[0])
                work.condition_bits = *(const long *)pv[0];
        }
    } else if (!std::strcmp(name, "shim_putstr") && menu_window(iv[0])) {
        MenuLine l;
        l.text = pv[0] ? (const char *)pv[0] : "";
        menu_window(iv[0])->lines.push_back(std::move(l));
    } else if (!std::strcmp(name, "shim_start_menu")) {
        if (Window *w = menu_window(iv[0]))
            clear_window(*w);
    } else if (!std::strcmp(name, "shim_end_menu")) {
        if (Window *w = menu_window(iv[0]))
            w->prompt = pv[0] ? (const char *)pv[0] : "";
    } else if (!std::strcmp(name, "shim_display_nhwindow")) {
        Window *w = menu_window(iv[0]);
        if (w && !w->lines.empty())
            run_menu(iv[0], NHB_PICK_NONE, nullptr);
    } else if (!std::strcmp(name, "shim_destroy_nhwindow")) {
        if (iv[0] >= 0 && iv[0] < MAX_WIN)
            wins[iv[0]] = Window();
    } else if (!std::strcmp(name, "shim_putstr") || !std::strcmp(name, "shim_raw_print")
               || !std::strcmp(name, "shim_raw_print_bold")) {
        if (pv[0])
            pending_messages.emplace_back((const char *)pv[0]);
    } else if (!std::strcmp(name, "shim_clear_nhwindow")) {
        if (Window *w = menu_window(iv[0])) {
            clear_window(*w);
        } else if (iv[0] >= 0 && iv[0] < MAX_WIN && wins[iv[0]].type == NHB_NHW_MAP) {
            for (int i = 0; i < N; i++) {
                work.terrain[i] = NHB_T_STONE;
                work.gclass[i] = NHB_G_UNEXPLORED;
                work.ch[i] = ' ';
                work.glyph[i] = -1; // Tiles that stay unexplored are never printed again
                work.mon[i] = -1;
            }
        }
    } else if (!std::strcmp(name, "shim_create_nhwindow")) {
        int id = 1; // reuse destroyed windows: menus come and go all game
        while (id < MAX_WIN && wins[id].used)
            id++;
        if (id < MAX_WIN) {
            wins[id] = Window();
            wins[id].used = true;
            wins[id].type = iv[0];
        }
        *(int *)ret = id;
    } else if (!std::strcmp(name, "shim_nh_poskey")) {
        int ch = 0;
        int16_t cx = 0, cy = 0;
        int mod = 0;
        if (saving) {
            ch = '\033';
        } else {
            publish(nullptr);
            Command c = wait_command();
            if (c.kind == Command::SAVE) {
                nh_request_save(); // the Core saves before the next command
                saving = true;
                ch = '\033';
            } else if (c.kind == Command::CLICK) {
                cx = (int16_t)c.x;
                cy = (int16_t)c.y;
                mod = NHB_CLICK_1;
            } else {
                ch = c.key;
            }
        }
        *(int *)ret = ch;
        if (pv[0]) *(int16_t *)pv[0] = cx;
        if (pv[1]) *(int16_t *)pv[1] = cy;
        if (pv[2]) *(int *)pv[2] = mod;
    } else if (!std::strcmp(name, "shim_delay_output")) {
        if (!saving)
            publish(nullptr, nullptr, true);
    } else if (!std::strcmp(name, "shim_nhgetch")) {
        *(int *)ret = saving ? '\033' : wait_key(nullptr);
    } else if (!std::strcmp(name, "shim_yn_function")) {
        const char *q = (const char *)pv[0];
        const char *choices = (const char *)pv[1];
        char def = (char)iv[0];
        char answer = def ? def : '\033';
        if (!saving) {
            for (;;) {
                int k = wait_key(q, choices);
                if (saving) break;
                if (k == '\033') {
                    answer = (choices && std::strchr(choices, 'q')) ? 'q'
                           : (choices && std::strchr(choices, 'n')) ? 'n' : answer;
                    break;
                }
                if (k == '\r' || k == '\n' || k == ' ') {
                    break; // default
                }
                if (!choices || !*choices || std::strchr(choices, k)) {
                    answer = (char)k;
                    break;
                }
            }
        }
        *(char *)ret = answer;
    } else if (!std::strcmp(name, "shim_select_menu")) {
        *(int *)ret = run_menu(iv[0], iv[1], (void **)pv[0]);
    } else if (!std::strcmp(name, "shim_player_selection_or_tty")) {
        *(unsigned char *)ret = 1; // role/race come from nethackrc (NETHACKOPTIONS names it, start_game)
    } else if (!std::strcmp(name, "shim_getlin")) {
        char *buf = (char *)pv[1];
        std::string text;
        if (buf) {
            if (wait_text(INPUT_GETLIN, (const char *)pv[0], text)) {
                size_t n = std::min(text.size(), (size_t)NHB_GETLIN_MAX);
                std::memcpy(buf, text.data(), n);
                buf[n] = 0;
            } else {
                buf[0] = '\033'; // the Core's "cancelled"
                buf[1] = 0;
            }
        }
    } else if (!std::strcmp(name, "shim_get_ext_cmd")) {
        std::string text;
        int idx = -1;
        int *m = nullptr;
        if (wait_text(INPUT_EXT_CMD, nullptr, text) && !text.empty()
            && extcmds_match(text.c_str(), NHB_ECM_EXACTMATCH | NHB_ECM_IGNOREAC, &m) == 1) // any listed command, not only autocomplete ones
            idx = m[0];
        *(int *)ret = idx;
    } else if (!std::strcmp(name, "shim_get_color_string")) {
        *(const char **)ret = "";
    } else if (!std::strcmp(name, "shim_getmsghistory")) {
        *(char **)ret = nullptr;
    } else if (ret && rt != 'v') {
        std::memset(ret, 0, rt == 'c' || rt == 'b' ? 1 : rt == '2' ? 2 : sizeof(void *));
    }
}

void core_main() {
    reset_work();
    char a0[] = "nethack", a1[] = "-u", a2[] = "Hero";
    char *argv[] = {a0, a1, a2, nullptr};
    int status = nhmain(3, argv);
    std::lock_guard<std::mutex> lk(mtx);
    game_status = status;
    game_ended = true;
}

PackedByteArray bytes(const uint8_t *p, int n) {
    PackedByteArray a;
    a.resize(n);
    std::memcpy(a.ptrw(), p, n);
    return a;
}

} // namespace

NetHackBridge::NetHackBridge() {}

NetHackBridge::~NetHackBridge() { save_and_stop(); }

void NetHackBridge::_bind_methods() {
    ClassDB::bind_method(D_METHOD("start_game", "runtime_dir"), &NetHackBridge::start_game);
    ClassDB::bind_method(D_METHOD("set_seed", "seed"), &NetHackBridge::set_seed);
    ClassDB::bind_method(D_METHOD("end_debug"), &NetHackBridge::end_debug);
    ClassDB::bind_method(D_METHOD("is_running"), &NetHackBridge::is_running);
    ClassDB::bind_static_method("NetHackBridge", D_METHOD("monster_name", "mon"), &NetHackBridge::monster_name);
    ClassDB::bind_static_method("NetHackBridge", D_METHOD("glyph_name", "glyph"), &NetHackBridge::glyph_name);
    ClassDB::bind_static_method("NetHackBridge", D_METHOD("corpse_species", "glyph"), &NetHackBridge::corpse_species);
    ClassDB::bind_static_method("NetHackBridge", D_METHOD("statue_species", "glyph"), &NetHackBridge::statue_species);
    ClassDB::bind_static_method("NetHackBridge", D_METHOD("trap_type", "glyph"), &NetHackBridge::trap_type);
    ClassDB::bind_method(D_METHOD("send_key", "key"), &NetHackBridge::send_key);
    ClassDB::bind_method(D_METHOD("send_click", "x", "y"), &NetHackBridge::send_click);
    ClassDB::bind_method(D_METHOD("send_menu", "picks"), &NetHackBridge::send_menu);
    ClassDB::bind_method(D_METHOD("send_text", "text"), &NetHackBridge::send_text);
    ClassDB::bind_method(D_METHOD("request_save"), &NetHackBridge::request_save);
    ClassDB::bind_method(D_METHOD("save_and_stop"), &NetHackBridge::save_and_stop);
    ADD_SIGNAL(MethodInfo("snapshot", PropertyInfo(Variant::DICTIONARY, "snapshot")));
    ADD_SIGNAL(MethodInfo("game_ended", PropertyInfo(Variant::INT, "status")));
    // Mirrored by dotnet/NetHack3D.Core/MapConstants.cs (NHB_PICK_*: Snapshot.cs MenuHow); game/Tests/SnapshotParserTest.cs (-- parser) checks they match.
    BIND_CONSTANT(NHB_COLS);
    BIND_CONSTANT(NHB_ROWS);
    BIND_CONSTANT(NHB_CANSEE);
    BIND_CONSTANT(NHB_COULDSEE);
    BIND_CONSTANT(NHB_LIT);
    BIND_CONSTANT(NHB_SEEN);
    BIND_CONSTANT(NHB_IN_PIT);
    BIND_CONSTANT(NHB_TRAP_ROLLING_BOULDER);
    BIND_CONSTANT(NHB_TRAP_SLEEPING_GAS);
    BIND_CONSTANT(NHB_G_TERRAIN);
    BIND_CONSTANT(NHB_G_MONSTER);
    BIND_CONSTANT(NHB_G_OBJECT);
    BIND_CONSTANT(NHB_G_EFFECT);
    BIND_CONSTANT(NHB_G_UNEXPLORED);
    BIND_CONSTANT(NHB_T_NONE);
    BIND_CONSTANT(NHB_T_STONE);
    BIND_CONSTANT(NHB_T_WALL);
    BIND_CONSTANT(NHB_T_FLOOR);
    BIND_CONSTANT(NHB_T_CORRIDOR);
    BIND_CONSTANT(NHB_T_DOORWAY);
    BIND_CONSTANT(NHB_T_DOOR_OPEN);
    BIND_CONSTANT(NHB_T_DOOR_CLOSED);
    BIND_CONSTANT(NHB_T_STAIRS_UP);
    BIND_CONSTANT(NHB_T_STAIRS_DOWN);
    BIND_CONSTANT(NHB_T_FEATURE);
    BIND_CONSTANT(NHB_T_TREE);
    BIND_CONSTANT(NHB_T_BARS);
    BIND_CONSTANT(NHB_T_WATER);
    BIND_CONSTANT(NHB_T_LAVA);
    BIND_CONSTANT(NHB_T_PIT);
    BIND_CONSTANT(NHB_PICK_NONE);
    BIND_CONSTANT(NHB_PICK_ONE);
    BIND_CONSTANT(NHB_PICK_ANY);
}

void NetHackBridge::_notification(int what) {
    if (what == NOTIFICATION_WM_CLOSE_REQUEST || what == NOTIFICATION_EXIT_TREE)
        save_and_stop();
}

void NetHackBridge::set_seed(int64_t seed) {
    nhb_set_seed((unsigned long) seed);
}

void NetHackBridge::end_debug() {
    std::lock_guard<std::mutex> lk(mtx); // the Core thread reads the flag after it takes the next input, under mtx
    nhb_end_debug();
}

bool NetHackBridge::start_game(const String &runtime_dir) {
    {
        std::lock_guard<std::mutex> lk(mtx);
        if (game_running)
            return false;
    }
    if (core_thread.joinable())
        core_thread.join();
    std::string dir = runtime_dir.utf8().get_data();
    if (chdir(dir.c_str()) != 0) {
        UtilityFunctions::push_error("NetHack runtime dir not found: ", runtime_dir);
        return false;
    }
    setenv("HACKDIR", dir.c_str(), 1);
    setenv("NETHACKDIR", dir.c_str(), 1);
    // Options and bindings come from the config file the game copies in.
    setenv("NETHACKOPTIONS", (dir + "/nethackrc").c_str(), 1);
    shim_graphics_set_callback(core_cb);
    host_umask = umask(022);
    umask(host_umask);
    umask_restored = false;
    {
        std::lock_guard<std::mutex> lk(mtx);
        commands.clear();
        published_queue.clear();
        game_ended = false;
        game_running = true;
    }
    core_thread = std::thread(core_main);
    set_process(true);
    return true;
}

String NetHackBridge::glyph_name(int glyph) {
    char buf[128];
    return String::utf8(nhb_glyph_name(glyph, buf, sizeof buf));
}

// Species id of a corpse glyph, -1 for anything else.
int NetHackBridge::corpse_species(int glyph) {
    return nhb_corpse_mon(glyph);
}

// Species id of a statue glyph, -1 for anything else.
int NetHackBridge::statue_species(int glyph) {
    return nhb_statue_mon(glyph);
}

// Trap type (include/trap.h) of a trap glyph, -1 for anything else.
int NetHackBridge::trap_type(int glyph) {
    return nhb_trap_type(glyph);
}

// Species name for a Snapshot "monsters" entry; mons[] is constant data.
String NetHackBridge::monster_name(int mon) {
    return String::utf8(nhb_mon_name(mon));
}

bool NetHackBridge::is_running() const {
    std::lock_guard<std::mutex> lk(mtx);
    return game_running;
}

void NetHackBridge::send_key(int key) {
    std::lock_guard<std::mutex> lk(mtx);
    commands.push_back({Command::KEY, key, 0, 0});
    cmd_cv.notify_one();
}

void NetHackBridge::send_click(int x, int y) {
    if (x < 0 || x >= COLS || y < 0 || y >= ROWS)
        return;
    std::lock_guard<std::mutex> lk(mtx);
    commands.push_back({Command::CLICK, 0, x, y});
    cmd_cv.notify_one();
}

void NetHackBridge::send_text(const String &text) {
    Command c{Command::TEXT, 0, 0, 0};
    c.text = text.utf8().get_data();
    std::lock_guard<std::mutex> lk(mtx);
    commands.push_back(std::move(c));
    cmd_cv.notify_one();
}

void NetHackBridge::send_menu(const PackedInt32Array &picks) {
    Command c{Command::MENU, 0, 0, 0};
    c.picks.assign(picks.ptr(), picks.ptr() + picks.size());
    std::lock_guard<std::mutex> lk(mtx);
    commands.push_back(std::move(c));
    cmd_cv.notify_one();
}

void NetHackBridge::request_save() {
    std::lock_guard<std::mutex> lk(mtx);
    if (!game_running)
        return;
    // Drop queued keys: the save happens at the next input wait.
    commands.clear();
    commands.push_back({Command::SAVE, 0, 0, 0});
    cmd_cv.notify_one();
}

void NetHackBridge::save_and_stop() {
    request_save();
    if (core_thread.joinable())
        core_thread.join();
    std::lock_guard<std::mutex> lk(mtx);
    game_running = false;
}

void NetHackBridge::_process(double) {
    std::vector<Snapshot> batch;
    bool ended = false;
    int status = 0;
    {
        std::lock_guard<std::mutex> lk(mtx);
        if (!published_queue.empty()) {
            batch.reserve(published_queue.size());
            while (!published_queue.empty()) {
                batch.push_back(std::move(published_queue.front()));
                published_queue.pop_front();
            }
        }
        if (game_ended && game_running) {
            ended = true;
            status = game_status;
            game_running = false;
        }
    }
    for (const Snapshot &s : batch) {
        Dictionary d;
        d["step"] = s.step;
        d["terrain"] = bytes(s.terrain, N);
        d["flags"] = bytes(s.flags, N);
        d["gclass"] = bytes(s.gclass, N);
        d["color"] = bytes(s.color, N);
        PackedInt32Array ch;
        ch.resize(N);
        std::memcpy(ch.ptrw(), s.ch, sizeof s.ch);
        d["chars"] = ch;
        PackedInt32Array mon;
        mon.resize(N);
        std::memcpy(mon.ptrw(), s.mon, sizeof s.mon);
        d["monsters"] = mon;
        PackedInt32Array glyphs;
        glyphs.resize(N);
        std::memcpy(glyphs.ptrw(), s.glyph, sizeof s.glyph);
        d["glyphs"] = glyphs;
        Array lights;
        for (const nhb_light &l : s.lights)
            lights.push_back(Vector3i(l.x, l.y, l.radius));
        d["lights"] = lights;
        d["hero"] = Vector2i(s.hero_x, s.hero_y);
        d["depth"] = s.depth;
        d["dnum"] = s.dnum;
        if (!s.quest_role.empty())
            d["quest_role"] = String::utf8(s.quest_role.c_str());
        d["hp"] = s.hp;
        d["hp_max"] = s.hp_max;
        Array events;
        for (const nhb_event &e : s.events) {
            if (e.kind < NHB_EV_HIT || e.kind > NHB_EV_HERO_DIE)
                continue;
            Dictionary ev;
            ev["kind"] = String(EVENT_KINDS[e.kind]);
            ev["x"] = e.x;
            ev["y"] = e.y;
            ev["from_x"] = e.fx;
            ev["from_y"] = e.fy;
            ev["mon"] = e.mon;
            events.push_back(ev);
        }
        d["events"] = events;
        Array vanishes;
        for (const nhb_vanish &v : s.vanishes) {
            Dictionary vd;
            vd["from_x"] = v.fx;
            vd["from_y"] = v.fy;
            vd["x"] = v.tx;
            vd["y"] = v.ty;
            vd["mon"] = v.mon;
            vanishes.push_back(vd);
        }
        d["vanishes"] = vanishes;
        Dictionary status;
        for (int i = 0; i < NHB_BL_FIELDS; i++)
            status[nhb_status_key(i)] = String::utf8(s.status[i].c_str()).strip_edges();
        d["status"] = status;
        Dictionary status_info;
        for (int i = 0; i < NHB_BL_FIELDS; i++) {
            Dictionary f;
            f["color"] = s.status_color[i];
            f["percent"] = s.status_percent[i];
            f["change"] = s.status_change[i];
            status_info[nhb_status_key(i)] = f;
        }
        d["status_info"] = status_info;
        const char *cond[MAX_CONDITIONS];
        int nc = nhb_condition_names(s.condition_bits, cond, MAX_CONDITIONS);
        PackedStringArray conditions;
        for (int i = 0; i < nc; i++)
            conditions.push_back(String::utf8(cond[i]));
        d["conditions"] = conditions;
        Array invent;
        for (const nhb_item &it : s.invent) {
            Dictionary e;
            e["letter"] = String::chr(it.letter);
            e["class"] = String::chr(it.oclass_sym);
            e["glyph"] = it.glyph;
            e["glyph_ch"] = it.ch > 0 ? String::chr(it.ch) : String();
            e["glyph_color"] = it.color;
            e["quantity"] = (int64_t)it.quan;
            e["buc"] = String(nhb_buc_name(it.buc));
            e["slot"] = String(it.slot ? it.slot : "");
            e["name"] = String::utf8(it.name);
            invent.push_back(e);
        }
        d["invent"] = invent;
        Array here;
        for (const nhb_item &it : s.here) {
            Dictionary e;
            e["class"] = String::chr(it.oclass_sym);
            e["glyph"] = it.glyph;
            e["glyph_ch"] = it.ch > 0 ? String::chr(it.ch) : String();
            e["glyph_color"] = it.color;
            e["quantity"] = (int64_t)it.quan;
            e["buc"] = String(nhb_buc_name(it.buc));
            e["name"] = String::utf8(it.name);
            here.push_back(e);
        }
        d["here"] = here;
        d["here_total"] = s.here_total;
        d["here_feature"] = String::utf8(s.here_feature.c_str());
        Array spells;
        for (const nhb_spell &sp : s.spells) {
            Dictionary e;
            e["letter"] = String::chr(sp.letter);
            e["name"] = String::utf8(sp.name ? sp.name : "");
            e["level"] = sp.level;
            e["school"] = String(sp.school ? sp.school : "");
            e["pw"] = sp.pw;
            e["fail"] = sp.fail;
            e["retention"] = String::utf8(sp.retention);
            spells.push_back(e);
        }
        d["spells"] = spells;
        PackedStringArray msgs;
        for (const std::string &m : s.messages)
            msgs.push_back(String::utf8(m.c_str()));
        d["messages"] = msgs;
        d["prompt"] = String::utf8(s.prompt.c_str());
        d["choices"] = String::utf8(s.choices.c_str());
        Dictionary menu;
        if (s.menu_how >= 0) {
            menu["how"] = s.menu_how;
            menu["prompt"] = String::utf8(s.menu_prompt.c_str());
            Array items;
            for (const MenuLine &l : s.menu) {
                Dictionary it;
                it["letter"] = l.letter ? String::chr(l.letter) : String();
                it["text"] = String::utf8(l.text.c_str());
                it["selectable"] = l.selectable;
                it["selected"] = l.selected;
                it["glyph_ch"] = l.glyph_ch > 0 ? String::chr(l.glyph_ch) : String();
                it["glyph_color"] = l.glyph_color;
                it["is_object"] = l.is_object;
                items.push_back(it);
            }
            menu["items"] = items;
        }
        d["menu"] = menu;
        Dictionary input;
        if (s.input_kind != INPUT_NONE) {
            input["kind"] = String(s.input_kind == INPUT_GETLIN ? "getlin" : "ext_cmd");
            input["prompt"] = String::utf8(s.input_prompt.c_str());
            Array cmds;
            for (const nhb_ext_cmd &e : s.ext_cmds) {
                Array pair;
                pair.push_back(String::utf8(e.name));
                pair.push_back(String::utf8(e.desc));
                cmds.push_back(pair);
            }
            input["commands"] = cmds;
        }
        d["text_input"] = input;
        if (s.getpos)
            d["getpos"] = Vector2i(s.getpos_x, s.getpos_y);
        emit_signal("snapshot", d);
    }
    if (ended) {
        if (core_thread.joinable())
            core_thread.join();
        emit_signal("game_ended", status);
    }
}
