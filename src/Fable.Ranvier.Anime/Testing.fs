/// <summary>Deterministic stepping of anime's engine, for tests that control the clock.</summary>
/// <remarks>
/// anime reads time from <c>performance.now</c>, captured when <c>animejs</c> is first imported. A test mocks that clock
/// before the import, calls <c>manual</c>, then advances the mocked time and calls <c>step</c>. anime starts each
/// resumed tickable 12 ms early, so a read after advancing <c>t</c> ms shows the value at <c>t + 12</c> ms.
/// </remarks>
module Fable.Ranvier.Anime.Testing

/// <summary>Stops the engine ticking on animation frames and on document visibility, leaving ticks to <c>step</c>.</summary>
let manual () =
    Engine.settings.useDefaultMainLoop <- false
    Engine.settings.pauseOnDocumentHidden <- false

/// <summary>Advances every running tickable to the current time.</summary>
let step () =
    Engine.settings.update ()

/// <summary>Advances every running tickable to a timestamp in milliseconds on the performance clock.</summary>
let stepAt (timestamp: float) =
    Engine.update timestamp
