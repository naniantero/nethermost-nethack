# NetHack as a pinned fork, as a git submodule

The Core comes from the NetHack development branch, which changes constantly and can break save files between commits. A released app must load its players' saves, and the NGPL requires our changes to be public. So we fork NetHack on GitHub, pin one commit, make our patches there (exit handling, zlib, mobile build), and include the fork in this repo as a git submodule. Moving to a newer upstream is a deliberate step that checks save compatibility.
