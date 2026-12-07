# NetHack's rules stay unchanged

The game is NetHack: turn-based, the same Commands, the same outcomes. This project changes only how it looks and how it is controlled. The Core is the only authority on game state: the 3D view never predicts, simulates or overrides anything, it only shows Snapshots and sends Commands. Real-time play, rebalancing and new content are out of scope. The audience is newcomers drawn in by the visuals, so help goes into a clear UI and tooltips, never into changed rules.
