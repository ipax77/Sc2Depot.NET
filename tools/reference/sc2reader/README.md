# Independent build-order oracle

These are unchanged files from [ggtracker/sc2reader](https://github.com/ggtracker/sc2reader),
revision `382b19359d9031ffbc1efe3cda211c8a91fabd09`. `upstream.lock.json` records
original paths and Git blob hashes. `LICENSE.txt` is the original MIT license,
Copyright (c) 2011–2013 Graylin Kim. All files are development-only resources.

`../verify_build_order.py` imports `decoders.py` independently of the schema
reference and extracts `GameSummary.load_player_stats` from `resources.py` using
Python AST without changing that method. Its dependencies are supplied using
standard-library objects; unrelated replay, map, and network paths are not loaded.
`test_all.py` preserves the upstream fixture assertions and is not run as a suite.
No installed `sc2reader` package is needed. See the
[fixture validation contract](../../../samples/build-order/README.md).
