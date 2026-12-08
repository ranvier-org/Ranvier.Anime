---
title: Testing and costs
order: 3
description: Deterministic animation tests on a manual anime clock under jsdom and Playwright, and the bundle cost of the bindings.
---

## A manual clock under jsdom

Install DOM globals and mock `performance.now` **before importing anime**: it captures that clock,
`requestAnimationFrame` and browser detection at import time. Then load the compiled F# checks:

```js
import test, { mock } from "node:test";
import { JSDOM } from "jsdom";

const dom = new JSDOM("<!doctype html><body></body>");
globalThis.window = dom.window;
globalThis.document = dom.window.document;
for (const name of ["Node", "Element", "HTMLElement", "SVGElement", "NodeList", "HTMLCollection", "getComputedStyle"])
  globalThis[name] = dom.window[name];
globalThis.requestAnimationFrame = dom.window.requestAnimationFrame = () => 0;
let time = 1000;
mock.method(performance, "now", () => time);

const { checks } = await import("./generated/Checks.js");
for (const [name, check] of checks) test(name, () => check(ms => { time += ms; }));
```

Each F# check advances mocked time, ticks the engine and asserts the resulting style:

```fsharp
open Fable.Core
open Fable.Ranvier.Anime

[<Emit("document.body.appendChild(document.createElement($0))")>]
let createElement (tag: string) : TS.Dom.Element = jsNative

[<Emit("$0.style.opacity")>]
let opacityOf (element: TS.Dom.Element) : string = jsNative

/// Advances the mocked clock by the given milliseconds.
type Clock = float -> unit

let linearFade (advance: Clock) =
    Testing.manual ()
    let card = createElement "div"
    Anime.animate (card, Anim (opacity = Value.fromTo (0, 1), duration = 1000, ease = Ease.linear)) |> ignore

    let samples =
        [
            for step in 0..4 do
                advance (if step = 0 then 0. else 250.)
                Testing.step ()
                opacityOf card
        ]

    if samples <> [ "0"; "0.262"; "0.512"; "0.762"; "1" ] then
        failwithf "Unexpected opacities %A" samples

let checks = [| "a linear fade reads the same values every run", linearFade |]
```

- `Testing.manual ()` sets `Engine.settings.useDefaultMainLoop` and `pauseOnDocumentHidden` to
  false, which leaves every tick to `Testing.step ()`.
- `Testing.step ()` advances every running tickable to the current mocked time.
- Each read runs 12 ms ahead of the mocked time: anime starts a resumed tickable 12 ms early to force
  a frame on the next tick, so the fade above reads 0.262 after 250 ms, every run.
- `Reactive.policy ()` is `Full` under jsdom, which has no `matchMedia`; a test writes the signal to
  check the `Reduced` paths.

jsdom has no layout and no Web Animations. `animate`, `Utils.set`, `revert`, animatables, timelines
and a layout's `record ()` run as in a browser. `splitText`, `onScroll` and `createDraggable` need
stubs of `ResizeObserver`, `DOMPoint` and `DOMMatrix`, and a FLIP layout's transforms, which run
through the Web Animations API, do not move.
The [bindings suite](https://github.com/ranvier-org/Ranvier.Anime.NET/blob/main/tests/Fable.Ranvier.Anime.Tests/anime.test.mjs)
holds a complete set of globals for these checks.

## Playwright

In a browser, `page.clock` controls the same two inputs. Install the clock, paused, before the page's
scripts run, so anime captures the controlled performance clock and frame callback:

```js
const start = new Date("2026-10-21T09:00:00Z").getTime();
await page.clock.install({ time: start });
await page.clock.pauseAt(start + 1);
await page.goto("/kanban/");
await page.clock.runFor(120);   // samples an animation 120 ms in
```

`page.clock.runFor (ms)` moves every anime animation by `ms`. The Web Animations API runs on the
browser's own timeline, outside the page clock: a FLIP test asserts that `element.getAnimations ()`
holds the layout's animation, calls `finish ()` on it, then asserts the final boxes.

## Bundle costs

The bindings size check bundles the same animation twice with rolldown, once through the compiled Fable bindings and once through a direct JavaScript import. CI compares their minified, gzipped sizes. See the [measured sizes and permitted overhead](https://github.com/ranvier-org/Ranvier.Anime.NET/blob/main/docs/research/motion/bindings-bundle.json).

- The emitted `Fable.Ranvier.Anime` modules hold no `curry`, `uncurry`, `partialApply` or `createObj`.
- The bundle cost of the `Ranvier.View.Anime` Motion parts is documented with
  [Ranvier.View](https://ranvier-org.github.io/Ranvier.View.NET/view/motion-testing/#bundle-costs).
