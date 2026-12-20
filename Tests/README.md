# Leaderboard tests

Run the editor and play-mode suites in a disposable Unity 6000.7.0f1 project with licensed Odin Inspector 4.1 and `ODIN_INSPECTOR_4_1`. Resolve the package from the RiseOn registry and keep vendor SDKs in the platform project that needs them.

The tests cover catalog generation, typed score keys, native adapter boundaries, boot ordering, and deterministic editor output. Build acceptance uses the current package APIs and does not depend on compatibility shims.
