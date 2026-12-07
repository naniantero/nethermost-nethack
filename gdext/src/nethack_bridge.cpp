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

#include <condition_variable>
#include <cstdarg>
#include <cstdint>
#include <cstdlib>
#include <cstring>
#include <deque>
#include <mutex>
#include <string>
#include <thread>
#include <unistd.h>
#include <vector>

extern "C" {
#include "nhbridge.h"
int nhmain(int argc, char *argv[]);
void nh_request_save(void);
typedef void (*shim_callback_t)(const char *name, void *ret_ptr, const char *fmt, ...);
void shim_graphics_set_callback(shim_callback_t cb);
}

using namespace godot;

namespace {

constexpr int COLS = NHB_COLS, ROWS = NHB_ROWS, N = COLS * ROWS;
constexpr int NHW_MAP = 3; // include/wintype.h
constexpr int CLICK_1 = 1; // include/wintype.h
constexpr int MAX_LIGHTS = 64;

struct Snapshot {
    uint64_t serial = 0;
    uint8_t terrain[N] = {};
    uint8_t flags[N] = {};
    uint8_t gclass[N] = {};
    uint8_t color[N] = {};
    int32_t ch[N] = {};
    int32_t mon[N] = {};
    std::vector<nhb_light> lights;
    int hero_x = 0, hero_y = 0, depth = 0;
    std::vector<std::string> messages;
    std::string prompt;
};

struct Command {
    enum Kind { KEY, CLICK, SAVE } kind;
    int key, x, y;
};

// --- shared between threads, under mtx ---
std::mutex mtx;
std::condition_variable cmd_cv;
std::deque<Command> commands;
Snapshot published;
bool published_new = false;
bool game_running = false;
bool game_ended = false;
int game_status = 0;
std::thread core_thread;

// --- Core thread only ---
Snapshot work;
std::vector<std::string> pending_messages;
int wintype[64];
int next_win = 1;
bool saving = false; // after a Background save, answer every prompt with ESC

void reset_work() {
    work = Snapshot();
    for (int i = 0; i < N; i++) {
        work.terrain[i] = NHB_T_STONE;
        work.gclass[i] = NHB_G_UNEXPLORED;
        work.ch[i] = ' ';
        work.mon[i] = -1;
    }
    pending_messages.clear();
    std::memset(wintype, 0, sizeof wintype);
    next_win = 1;
    saving = false;
}

// Called on the Core thread while the Core waits for input: Core state is valid.
void publish(const char *prompt) {
    nhb_fill_tiles(work.flags);
    nhb_hero(&work.hero_x, &work.hero_y, &work.depth);
    nhb_light buf[MAX_LIGHTS];
    int n = nhb_get_lights(buf, MAX_LIGHTS);
    work.lights.assign(buf, buf + (n < MAX_LIGHTS ? n : MAX_LIGHTS));
    std::lock_guard<std::mutex> lk(mtx);
    work.serial = published.serial + 1;
    work.prompt = prompt ? prompt : "";
    published = work;
    published.messages = std::move(pending_messages);
    pending_messages.clear();
    published_new = true;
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
int wait_key(const char *prompt) {
    publish(prompt);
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

void on_print_glyph(int win, int x, int y, const void *gi) {
    if (win < 0 || win >= 64 || wintype[win] != NHW_MAP || !gi)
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
    if (g.terrain != NHB_T_NONE)
        work.terrain[i] = (uint8_t)g.terrain;
    else if (work.terrain[i] == NHB_T_STONE && g.gclass != NHB_G_EFFECT)
        work.terrain[i] = NHB_T_FLOOR; // something stands here: ground under it
}

void core_cb(const char *name, void *ret, const char *fmt, ...) {
    va_list ap;
    int iv[8] = {0};
    void *pv[8] = {nullptr};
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

    if (!std::strcmp(name, "shim_print_glyph")) {
        on_print_glyph(iv[0], iv[1], iv[2], pv[0]);
    } else if (!std::strcmp(name, "shim_putstr") || !std::strcmp(name, "shim_raw_print")
               || !std::strcmp(name, "shim_raw_print_bold")) {
        if (pv[0])
            pending_messages.emplace_back((const char *)pv[0]);
    } else if (!std::strcmp(name, "shim_clear_nhwindow")) {
        if (iv[0] >= 0 && iv[0] < 64 && wintype[iv[0]] == NHW_MAP) {
            for (int i = 0; i < N; i++) {
                work.terrain[i] = NHB_T_STONE;
                work.gclass[i] = NHB_G_UNEXPLORED;
                work.ch[i] = ' ';
            }
        }
    } else if (!std::strcmp(name, "shim_create_nhwindow")) {
        int id = next_win++;
        if (id < 64)
            wintype[id] = iv[0];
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
                mod = CLICK_1;
            } else {
                ch = c.key;
            }
        }
        *(int *)ret = ch;
        if (pv[0]) *(int16_t *)pv[0] = cx;
        if (pv[1]) *(int16_t *)pv[1] = cy;
        if (pv[2]) *(int *)pv[2] = mod;
    } else if (!std::strcmp(name, "shim_nhgetch")) {
        *(int *)ret = saving ? '\033' : wait_key(nullptr);
    } else if (!std::strcmp(name, "shim_yn_function")) {
        const char *q = (const char *)pv[0];
        const char *choices = (const char *)pv[1];
        char def = (char)iv[0];
        char answer = def ? def : '\033';
        if (!saving) {
            for (;;) {
                int k = wait_key(q);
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
        *(int *)ret = 0; // menus not built yet: nothing selected
        if (pv[0]) *(void **)pv[0] = nullptr;
    } else if (!std::strcmp(name, "shim_player_selection_or_tty")) {
        *(unsigned char *)ret = 1; // role/race come from NETHACKOPTIONS
    } else if (!std::strcmp(name, "shim_getlin")) {
        char *buf = (char *)pv[1];
        if (buf) { buf[0] = '\033'; buf[1] = 0; }
    } else if (!std::strcmp(name, "shim_get_ext_cmd")) {
        *(int *)ret = -1;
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
    ClassDB::bind_method(D_METHOD("is_running"), &NetHackBridge::is_running);
    ClassDB::bind_static_method("NetHackBridge", D_METHOD("monster_name", "mon"), &NetHackBridge::monster_name);
    ClassDB::bind_method(D_METHOD("send_key", "key"), &NetHackBridge::send_key);
    ClassDB::bind_method(D_METHOD("send_click", "x", "y"), &NetHackBridge::send_click);
    ClassDB::bind_method(D_METHOD("request_save"), &NetHackBridge::request_save);
    ClassDB::bind_method(D_METHOD("save_and_stop"), &NetHackBridge::save_and_stop);
    ADD_SIGNAL(MethodInfo("snapshot", PropertyInfo(Variant::DICTIONARY, "snapshot")));
    ADD_SIGNAL(MethodInfo("game_ended", PropertyInfo(Variant::INT, "status")));
    BIND_CONSTANT(NHB_COLS);
    BIND_CONSTANT(NHB_ROWS);
}

void NetHackBridge::_notification(int what) {
    if (what == NOTIFICATION_WM_CLOSE_REQUEST || what == NOTIFICATION_EXIT_TREE)
        save_and_stop();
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
    {
        std::lock_guard<std::mutex> lk(mtx);
        commands.clear();
        published = Snapshot();
        published_new = false;
        game_ended = false;
        game_running = true;
    }
    core_thread = std::thread(core_main);
    set_process(true);
    return true;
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
    Snapshot s;
    bool have = false, ended = false;
    int status = 0;
    {
        std::lock_guard<std::mutex> lk(mtx);
        if (published_new) {
            s = std::move(published);
            published.serial = s.serial;
            published_new = false;
            have = true;
        }
        if (game_ended && game_running) {
            ended = true;
            status = game_status;
            game_running = false;
        }
    }
    if (have) {
        Dictionary d;
        d["serial"] = (int64_t)s.serial;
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
        Array lights;
        for (const nhb_light &l : s.lights)
            lights.push_back(Vector3i(l.x, l.y, l.radius));
        d["lights"] = lights;
        d["hero"] = Vector2i(s.hero_x, s.hero_y);
        d["depth"] = s.depth;
        PackedStringArray msgs;
        for (const std::string &m : s.messages)
            msgs.push_back(String::utf8(m.c_str()));
        d["messages"] = msgs;
        d["prompt"] = String::utf8(s.prompt.c_str());
        emit_signal("snapshot", d);
    }
    if (ended) {
        if (core_thread.joinable())
            core_thread.join();
        emit_signal("game_ended", status);
    }
}
