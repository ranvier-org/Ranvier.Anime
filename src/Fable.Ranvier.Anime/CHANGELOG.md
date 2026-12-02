---
last_commit_released: ce2ad4e7a314af80882ca85b1667e27161cd5dde
updaters:
  - regex:
      file: Fable.Ranvier.Anime.fsproj
      pattern: (?<=<Version>)[^<]+(?=</Version>)
---

# Changelog

This changelog is generated from conventional commits by [EasyBuild.ShipIt](https://github.com/easybuild-org/EasyBuild.ShipIt).

## 0.4.0 - 2026-12-02

### 🚀 Features

* *(fable)* Migrate bindings and browser consumers to anime.js 5 (#66) ([ce2ad4e](https://github.com/ranvier-org/Ranvier.Anime/commit/ce2ad4e7a314af80882ca85b1667e27161cd5dde))

<strong><small>[View changes on Github](https://github.com/ranvier-org/Ranvier.Anime/compare/066ad1951f73b393e0ee8495bf250266620b6ee9..ce2ad4e7a314af80882ca85b1667e27161cd5dde)</small></strong>

## 0.3.0 - 2026-11-30

### 🐞 Bug Fixes

* *(anime)* Isolate reentrant Scope.Refresh, guard MotionSlot adoption, fix Reactive.track disposal, and tighten WAAPI/Spring/differential edge cases (#61) ([bb0c149](https://github.com/ranvier-org/Ranvier.Anime/commit/bb0c149d004e3e1c873a6b0695eb3afcb0d6d2ff))

### ⚡ Performance Improvements

* *(anime)* Struct frame lease, linear composition teardown, indexed FLIP, and O(1) Replace keyframe tail (#62) ([f0b6b19](https://github.com/ranvier-org/Ranvier.Anime/commit/f0b6b19a79fad32e02c28a6ce65112f9e1745fa7))

<strong><small>[View changes on Github](https://github.com/ranvier-org/Ranvier.Anime/compare/8dadb22b73a065c314bcf38c4cabc498e382e946..066ad1951f73b393e0ee8495bf250266620b6ee9)</small></strong>

## 0.2.0 - 2026-11-23

### 🐞 Bug Fixes

* *(anime)* Resolve pass-2 proof-lifted correctness bugs (#37-#41) and expand benchmarks (#42) ([b7fd6a5](https://github.com/ranvier-org/Ranvier.Anime/commit/b7fd6a5f687a993018f05e767cfd20fe32fd1247))
* *(deps)* Reference Ranvier.Css.Core from Fable.Ranvier.Anime (#46) ([b883108](https://github.com/ranvier-org/Ranvier.Anime/commit/b8831085c02571765b9aca6faff48bfa79412695))
* *(fable)* Use traced Ranvier.Css.Core dependency and align sibling cohort ([8dadb22](https://github.com/ranvier-org/Ranvier.Anime/commit/8dadb22b73a065c314bcf38c4cabc498e382e946))

### ⚡ Performance Improvements

* *(anime)* O(1) indexed AutoLayout, fast empty-style snapshots & View/Scroll polish (#45) ([74a181b](https://github.com/ranvier-org/Ranvier.Anime/commit/74a181bdad78261c3f6719369bd63149d4b606a7))

<strong><small>[View changes on Github](https://github.com/ranvier-org/Ranvier.Anime/compare/a067d3dfac4e501d5f1719d6bf8866862268071d..8dadb22b73a065c314bcf38c4cabc498e382e946)</small></strong>

## 0.1.45 - 2026-11-14

### 🐞 Bug Fixes

* *(deps)* Build against Ranvier 0.2.0, the stable Dom and Css cohort and the View DSL, and move both packages to the stable channel (#14) ([a067d3d](https://github.com/ranvier-org/Ranvier.Anime/commit/a067d3dfac4e501d5f1719d6bf8866862268071d))

<strong><small>[View changes on Github](https://github.com/ranvier-org/Ranvier.Anime/compare/25b7a02ee23ef59f56d429eedf468dbc3fd411c6..a067d3dfac4e501d5f1719d6bf8866862268071d)</small></strong>

## 0.1.45-rc.2 - 2026-11-11

### 🏗️ Breaking changes

* *(anime)* The portable surface over anime.js; the bindings move to Fable.Ranvier.Anime ([04493cd](https://github.com/ranvier-org/Ranvier.Anime/commit/04493cd1782967fd5784561dd31d2737895b2b37))

### 🚀 Features

* *(view-anime)* Motion is one source over the portable surface ([fb05e26](https://github.com/ranvier-org/Ranvier.Anime/commit/fb05e26b1cc778474e3709cf1530f1f380e32e21))

<strong><small>[View changes on Github](https://github.com/ranvier-org/Ranvier.Anime/compare/b42f59bb0bc055cc22b1803bc80c678a84e01f9b..25b7a02ee23ef59f56d429eedf468dbc3fd411c6)</small></strong>

## 0.1.45-rc.1 - 2026-11-09

### 🐞 Bug Fixes

* *(anime)* Make the CSS animation runtime public (#1) ([cea6059](https://github.com/ranvier-org/Ranvier.Anime/commit/cea60593bc2231bdfd56e454c35ddb040943d123))

<strong><small>[View changes on Github](https://github.com/ranvier-org/Ranvier.Anime/compare/4d9263fe73a9bb1c5ac36d27c22e905fa493f080..cea60593bc2231bdfd56e454c35ddb040943d123)</small></strong>

## 0.1.44

Published from ranvier-org/Ranvier.View, where it shared a version with `Ranvier.View.Anime`. See that repository's
history for earlier changes.
