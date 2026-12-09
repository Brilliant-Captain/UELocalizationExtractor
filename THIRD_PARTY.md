# Third-party provenance

- Extraction core: VD42/UE4TextExtractor, base commit 37991af3c0ec824cac31ce0eba360931707fec8d. Original MIT NON-AI license retained at LICENSE; it is not standard MIT.
- retoc: local 0.1.5 snapshot with UE5.8 extensions and documented Workbench changes, MIT. The snapshot is not asserted to equal an upstream release commit. See third_party/retoc/WORKBENCH-CHANGES.md.
- repak: 0.2.2, source based on 71d06644 from trumank/repak, MIT OR Apache-2.0.
- oozextract: 0.5.7, MIT; pinned in Cargo.lock.
- Capstone: 5.0.7, original license and binary SHA256 in third_party/capstone.
- ICU: 69.1 headers and pinned original release libraries; Unicode license in lib/ICU-LICENSE.txt. Debug libraries are not shipped.
- React, shadcn/ui and dependencies: licenses collected in the built payload; npm lockfile retained.
- Microsoft WebView2 SDK: its own license; system Runtime required for GUI.
- Unreal Engine icon: devicons/devicon unrealengine-original.svg; identifies the target engine, no affiliation with Epic Games.
- AESDumpster: external website link only. No upstream source/signature/exclusion database is redistributed in this repository. Local scanning uses independently written C7 store decoding and container validation.

Repository QA fixtures are synthetic or supplied by repak's test suite. Game resources and private localization CSVs are not distributed.
