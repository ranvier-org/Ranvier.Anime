import { waapi } from './generated/Surface.js';
import { waapiCompletion as bindingCompletion } from './generated/RuntimeChecks.js';
import { waapiAsync, waapiInstance, waapiResult } from './generated/Portable/Surface.js';
export { browserExpressions, benchmarkRetargets } from './generated/CssChecks.js';

function check(condition, message) {
  if (!condition) throw new Error(message);
}

export async function waapiCompletion() {
  const target = document.createElement('div');
  document.body.appendChild(target);
  try {
    const animation = waapi(target);
    animation.pause();
    const lowLevel = bindingCompletion(animation);
    let notifications = 0;
    animation.onComplete = () => { notifications++; };
    const value = waapiResult(animation, self => {
      check(self === animation, 'WAAPI callback received a different instance');
      notifications++;
      return true;
    });
    const instance = waapiInstance(animation);
    animation.seek(animation.duration, true);
    await new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)));
    check(animation.completed && notifications === 0, 'muted WAAPI seek delivered completion');
    animation.restart();
    const [result, self, bound] = await Promise.all([value, instance, lowLevel]);
    check(result === true && self === animation && bound === animation && notifications === 2,
      'WAAPI completion did not deliver every subscriber with its declared result');
    check(await waapiAsync(animation, () => Promise.resolve('late')) === 'late',
      'late WAAPI completion failed to adopt the returned promise');
    let rejected = false;
    try { await waapiResult(animation, () => { throw new Error('WAAPI callback failed'); }); }
    catch (error) { rejected = error.message === 'WAAPI callback failed'; }
    check(rejected, 'WAAPI completion swallowed the callback error');
  } finally { target.remove(); }
}
