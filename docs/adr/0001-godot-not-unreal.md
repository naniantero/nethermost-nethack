# Godot, not Unreal

The app ships NetHack's Core inside it under the NetHack General Public License (NGPL), which requires the whole distributed work to be NGPL. Unreal's EULA §1(B)(ii) forbids combining the engine with code under such a license, so Unreal is ruled out. We use Godot 4 (MIT), which can be distributed under NGPL terms and exports to macOS, iOS and Android.

## Considered Options

- **Unreal, NetHack as a separate process**: arguably "aggregation" and allowed, but a legal gray area, and iOS cannot run a child process, so it would be macOS only.
- **Godot**: chosen. Its mobile renderer is weaker (no SDFGI or volumetric fog), but Unreal's Lumen and Nanite do not run on phones either, and the stylised, lighting-led look does not need them.

## Consequences

The unwritten Unreal plugin was deleted. Its design (Snapshot, light pool, camera) carries over to Godot. Game code is GDScript; only the Bridge is C/C++ (GDExtension).
