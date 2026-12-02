// anime evaluates `isBrowser` and captures `performance.now` when it is first imported, so the DOM globals and the controlled clock
// are in place before the compiled checks, and animejs with them, are imported.
import test from "node:test";
import assert from "node:assert/strict";
import { JSDOM } from "jsdom";

const dom = new JSDOM("<!doctype html><body></body>");
const globals = ["Node", "Element", "HTMLElement", "SVGElement", "NodeList", "HTMLCollection", "getComputedStyle", "requestAnimationFrame", "cancelAnimationFrame"];
globalThis.window = dom.window;
globalThis.document = dom.window.document;
for (const name of globals) globalThis[name] = dom.window[name];
let time = 1000;
Object.defineProperty(performance, "now", { value: () => time });

const { cases, prepare } = await import("./generated/AnimeChecks.js");
prepare();
const clock = ms => { time += ms; };
for (const [name, check] of cases) test(name, () => check(clock));
const { cases: cssCases } = await import("./generated/CssChecks.js");
for (const [name, check] of cssCases) test(name, () => check(clock));
const { cases: portableCases, delayedReplacement, reclaimReplacement, overlapSeek } = await import("./generated/PortableChecks.js");
for (const [name, check] of portableCases) test(name, () => check(clock));
const { BrowserParams_layout, LayoutOptions_get_Default } = await import("./generated/src/Fable.Ranvier.Anime/Portable/Contracts.js");
test("mutating layout defaults stays local and the serializer includes the changed property", () => {
  const changed = LayoutOptions_get_Default();
  const untouched = LayoutOptions_get_Default();
  changed.Properties[0] = "letter-spacing";
  assert.equal(untouched.Properties[0], "opacity");
  assert.equal(LayoutOptions_get_Default().Properties[0], "opacity");
  assert.deepEqual(BrowserParams_layout(changed).properties, ["letterSpacing"]);
  assert.equal(Object.hasOwn(BrowserParams_layout(untouched), "properties"), false);
});
test("portable: immediate replacement of an earlier scheduled width", () => {
  assert.equal(delayedReplacement(clock), "300px");
});
for (const restart of [true, false]) {
  test(`portable: ${restart ? "restart" : "play"} a replaced animation`, () => {
    assert.equal(reclaimReplacement(restart, clock), "100px");
  });
}
test("portable: seek backward across a width overlap while height is still owned", () => {
  assert.deepEqual(overlapSeek(), ["225px", ["25px", "25px"]]);
});
const sugar = await import("./generated/sugar/SugarChecks.js");
test("generated CSS sugars retain numeric metadata and typed Anime endpoints under Fable", () => sugar.run());
