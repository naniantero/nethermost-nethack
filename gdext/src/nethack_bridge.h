// The Bridge (GLOSSARY): runs the Core on its own thread (ADR 0002), publishes
// Snapshots for the game thread and takes Commands from it.
#pragma once

#include <godot_cpp/classes/node.hpp>
#include <godot_cpp/variant/dictionary.hpp>
#include <godot_cpp/variant/string.hpp>

namespace godot {

class NetHackBridge : public Node {
    GDCLASS(NetHackBridge, Node)

protected:
    static void _bind_methods();
    void _notification(int what);

public:
    NetHackBridge();
    ~NetHackBridge();

    // Start one game in runtime_dir (absolute path holding nhdat, sysconf,
    // nethackrc, save/).
    // Returns false if a game is already running.
    bool start_game(const String &runtime_dir);
    // Seeds the next game (0 = random): same seed, same dungeon and rolls. Call main thread, before start_game, never while a game runs.
    void set_seed(int64_t seed);
    // Turns wizard mode off for the rest of the running game (a test's setup used it). Main thread, while a game runs.
    void end_debug();
    bool is_running() const;
    static String monster_name(int mon);
    static String glyph_name(int glyph);
    static int corpse_species(int glyph);
    static int statue_species(int glyph);
    static int trap_type(int glyph);
    // Commands: a key (NetHack character code) or a click on a Tile.
    void send_key(int key);
    void send_click(int x, int y);
    void send_menu(const PackedInt32Array &picks);
    void send_text(const String &text); // answer to a getlin or get_ext_cmd
    // Background save: the Core saves and the game ends (game_ended follows).
    void request_save();
    // Background save and wait for the Core thread to finish. Used on quit.
    void save_and_stop();

    void _process(double delta) override;
};

} // namespace godot
