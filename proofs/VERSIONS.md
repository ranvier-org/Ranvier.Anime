# Toolchain

Platform: WSL, Ubuntu 24.04 LTS (distribution `Ubuntu`), opam 2.3.0 switch `ranvier-proofs`.
`build.sh` and `check.sh` re-execute themselves in that distribution when started from Git Bash or PowerShell;
set `RANVIER_WSL_DISTRO` to use another distribution name.

| Component | Version |
|---|---|
| OCaml | 4.14.2 (`ocaml-base-compiler`) |
| Rocq (`rocq-core`, `rocq-runtime`) | 9.1.0 |
| `rocq-stdlib` | 9.2.0 |
| stdpp (`rocq-stdpp`) | 1.13.0 |
| zarith | 1.14 |

`Ranvier.Anime` models playback timing and clock generation fencing, priority frame-queue scheduling, easing,
spring, and stagger curves, ECMAScript half-ceiling quantization, perceptual Lab/HCL colorimetry and gamut
projection, MVCC keyframe sibling transactions, three-mode (`None` / `Replace` / `Blend`) tween composition,
CSS transform caching and partial reversion, scroll and drag physics, FLIP coordinate projection, and
`Ranvier.View.Anime` motion lifecycle handoffs above the reactive core (`ranvier-org/Ranvier.NET`) and retained
view layer (`ranvier-org/Ranvier.View.NET`).

## Reproducing the switch

```sh
opam init --bare --disable-sandboxing --no-setup
opam switch create ranvier-proofs ocaml-base-compiler.4.14.2
eval "$(opam env --switch=ranvier-proofs)"
opam repo add rocq-released https://rocq-prover.org/opam/released
opam update
opam install -j16 rocq-core.9.1.0 rocq-stdlib.9.2.0 rocq-stdpp.1.13.0 zarith.1.14
```

## Differential check

`./build.sh proofs differential --count 400` compiles the committed `differential/engine.ml` with `ocamlopt` alone (no Rocq or
stdpp needed) and compares it against the compiled F# assemblies (`Ranvier.Anime`, `Ranvier.View.Anime`).

## Navigator site

`site.sh` renders the theories into `site/output/` with `Nacara.Plugin.Rocq` and `FSharp.Data.Rocq` at the
version pinned in `site/Ranvier.Anime.Proofs.Site.fsproj`. It checks that every `Theorem` and `Corollary` carries a
`(**md **...** *)` guarantee comment (`./build.sh proofs comments`), captures types and assumptions from the
compiled `.vo` files (`rocq-capture`), and builds the static pages under `--strict`.

## Commands

- Build: `./build.sh proofs build`
- Audit: `./build.sh proofs check`
- Navigator site: `./build.sh proofs site`
- Differential check: `./build.sh proofs differential [--count COUNT] [--seed SEED]`
- Run a command in the toolchain environment: `./build.sh proofs exec CMD -- ARGS`
