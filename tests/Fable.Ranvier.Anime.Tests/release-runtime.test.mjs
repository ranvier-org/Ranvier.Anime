import assert from "node:assert/strict";
import test from "node:test";
import { JSDOM } from "jsdom";

const { window } = new JSDOM("<!doctype html><body></body>");
let clock = 1000;
Object.defineProperty(performance, "now", { value: () => clock });
globalThis.window = window;
globalThis.document = window.document;
for (const key of ["Node", "Element", "HTMLElement", "SVGElement", "NodeList", "HTMLCollection", "getComputedStyle", "requestAnimationFrame", "cancelAnimationFrame"])
  globalThis[key] = window[key];
const runtime = await import("animejs");
const binding = await import("./generated/RuntimeChecks.js");
const shared = await import("./generated/Portable/Surface.js");
const fixtures = await import("./generated/Fixtures.js");
runtime.engine.useDefaultMainLoop = false;

test("spring stretch and colour parsing use the installed runtime", () => {
  assert.equal(binding.version, "5.0.0");
  assert.deepEqual(Array.from(binding.color("#1234")), [17, 34, 51, 0.267]);
  assert.deepEqual(Array.from(shared.color("#f00")), [255, 0, 0, 1]);
  const spring = binding.spring(100);
  assert.equal(spring.settlingDuration, runtime.spring({ bounce: 0.5 }).stretch(100).settlingDuration);
  const target = spring.minSettlingDuration + 1000;
  spring.stretch(target);
  assert.ok(Math.abs(spring.settlingDuration - target) <= spring.timeStep * 1000);
});

test("portable random utilities consume the real generator in call and target order", () => {
  const draw = binding.randomValue(42);
  assert.deepEqual([draw(), draw()], [64.1, 43.13]);
  assert.equal(binding.pick(42, ["a", "b", "c"]), runtime.utils.randomPick(["a", "b", "c"], runtime.utils.createSeededRandom(42)));
  assert.deepEqual(shared.randomDraws(42), [64.1, 43.13, "green", 99.71, 64.1]);
  assert.equal(shared.randomDraws(1000000000001.5)[4], 61.17);
  const targets = [{ x: 0 }, { x: 0 }];
  const animation = shared.randomAnimation(42, targets);
  animation.seek(100);
  assert.deepEqual(targets.map(t => t.x), [64.1, 43.13]);
  animation.seek(0).seek(100);
  assert.deepEqual(targets.map(t => t.x), [64.1, 43.13]);
});

test("authored stagger start shifts both range endpoints", () => {
  const position = fixtures.rangePosition();
  assert.deepEqual([{}, {}, {}].map(position), [300, 600, 900]);
});

test("seeded irregular easing follows the installed curve", () => {
  const sample = ease => [0, 0.25, 0.5, 0.75, 1].map(ease);
  const curve = sample(binding.irregular(42));
  assert.deepEqual(curve, sample(runtime.irregular(8, 0.8, 42)));
  assert.notDeepEqual(curve, sample(binding.irregular(43)));
});

test("timeline defaults and individual tweens honor construction-time muting", () => {
  const target = { x: 0, y: 0 };
  binding.mutedDefaults(target).complete();
  assert.equal(target.x, 0);
  binding.mutedTween(target).complete();
  assert.deepEqual([target.x, target.y], [0, 100]);
});

test("explicit performance timestamps drive engine and timer deltas", () => {
  const timer = binding.timer(false);
  timer.play();
  binding.step(clock += 20);
  binding.step(clock += 25);
  assert.deepEqual(binding.delta(timer), [25, 25]);
  timer.cancel();
});

test("construction-time muting suppresses target writes and completion delivery", async () => {
  const target = { x: 0 };
  const animation = binding.animate(target, true);
  let delivered = false;
  shared.animationResult(animation).then(() => { delivered = true; });
  animation.complete();
  await new Promise(resolve => setImmediate(resolve));
  assert.equal(target.x, 0);
  assert.equal(delivered, false);
  animation.cancel();
});

test("changing the mute flag controls new subscriptions and keeps existing tweens", async () => {
  const target = { x: 0 };
  const animation = binding.animate(target, false);
  const completion = shared.animationResult(animation);
  binding.setMuted(animation, true);
  assert.equal(binding.getMuted(animation), true);
  let mutedDelivery = false;
  shared.animationResult(animation).then(() => { mutedDelivery = true; });
  animation.seek(100);
  assert.equal(await completion, 100);
  assert.equal(target.x, 100);
  binding.setMuted(animation, false);
  assert.equal(await shared.animationResult(animation), 100);
  assert.equal(mutedDelivery, false);
});

test("completion composes callback results, resolves the handle and propagates errors", async () => {
  const timer = binding.timer(false);
  const result = binding.result(timer);
  const asyncResult = binding.asyncResult(timer);
  const instance = shared.timerCompletion(timer);
  const failure = assert.rejects(binding.failure(timer), /boom/);
  timer.complete();
  assert.deepEqual(await Promise.all([result, asyncResult]), [100, "done"]);
  assert.equal(await instance, timer);
  await failure;
});

test("soft revert restores the inline property without rewinding the animation", () => {
  const el = document.createElement("div");
  el.style.width = "5px";
  const animation = runtime.animate(el, { width: ["10px", "110px"], duration: 100, ease: "linear", autoplay: false });
  animation.seek(40);
  assert.equal(el.style.width, "50px");
  shared.revertAnimation(animation, false);
  assert.equal(el.style.width, "5px");
  assert.equal(animation.currentTime, 40);
});

test("timeline callbacks respect muting and synchronized children use their positions", () => {
  const timeline = binding.timeline();
  const calls = [];
  binding.call(timeline, false, self => calls.push(self));
  binding.call(timeline, true, () => assert.fail("muted timeline call"));
  const child = binding.timer(false);
  binding.sync(timeline, child);
  assert.equal(timeline.duration, 150);
  timeline.seek(100);
  assert.deepEqual(calls, [timeline]);
  assert.equal(child.currentTime, 50);
  timeline.revert();

  const staggered = binding.timeline();
  const children = [binding.timer(false), binding.timer(false)];
  binding.syncMany(staggered, children);
  assert.equal(staggered.duration, 200);
  staggered.seek(150);
  assert.deepEqual(children.map(t => t.currentTime), [100, 50]);
  staggered.revert();
});
