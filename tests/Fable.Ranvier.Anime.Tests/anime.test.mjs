// anime evaluates `isBrowser` and captures `Date.now` when it is first imported, so the DOM globals and the mocked Date
// are in place before the compiled checks, and animejs with them, are imported.
import test, { mock } from "node:test";
import assert from "node:assert/strict";
import { JSDOM } from "jsdom";

const dom = new JSDOM("<!doctype html><body></body>");
const globals = ["Node", "Element", "HTMLElement", "SVGElement", "NodeList", "HTMLCollection", "getComputedStyle", "requestAnimationFrame", "cancelAnimationFrame"];
globalThis.window = dom.window;
globalThis.document = dom.window.document;
for (const name of globals) globalThis[name] = dom.window[name];
mock.timers.enable({ apis: ["Date"], now: 1000 });

const { cases, prepare } = await import("./generated/AnimeChecks.js");
prepare();
const clock = ms => mock.timers.tick(ms);
for (const [name, check] of cases) test(name, () => check(clock));
const { cases: cssCases } = await import("./generated/CssChecks.js");
for (const [name, check] of cssCases) test(name, () => check(clock));
const { cases: portableCases } = await import("./generated/PortableChecks.js");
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
const sugar = await import("./generated/sugar/SugarChecks.js");
test("generated CSS sugars retain numeric metadata and typed Anime endpoints under Fable", () => sugar.run());
