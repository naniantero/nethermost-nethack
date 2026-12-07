# Monster models are built from data, roughly, early levels first

Monsters get 3D models built by a Blender script from per-species data (`art/monsters/`): a body plan (quadruped, and later humanoid, serpent, flyer, blob…) plus sizes, colours and sine-driven idle and walk loops. The first model, the little dog, took about 5 minutes including the pipeline; another species in an existing body plan is a JSON file. Models come first for the monsters of the first dungeon levels, at a rough level, to be refined later; every species without a model keeps its Card, so coverage can grow one species at a time. Models are scaled up from real size (dog ×1.8) because a real-size dog is a speck from the play camera.

## Considered options

- **CC0 packs** (Kenney Cube Pets, Quaternius Ultimate Monsters): rejected for now. They are pets or generic fantasy creatures in a cute style that does not fit, they cover few NetHack species, and mixing them with our own models would break the look. Their sites also block automated download.
- **Hand modelling** in Blender: rejected; slower per species and not repeatable by an agent.
