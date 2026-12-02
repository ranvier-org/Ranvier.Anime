namespace Ranvier.Anime

open Fable.Core

/// <summary>A spring whose playback duration can be stretched while preserving its easing curve.</summary>
type Spring(?mass: float, ?stiffness: float, ?damping: float, ?velocity: float, ?bounce: float, ?duration: float) =
    let spring =
        Fable.Ranvier.Anime.Anime.spring (
            ?mass = mass,
            ?stiffness = stiffness,
            ?damping = damping,
            ?velocity = velocity,
            ?bounce = bounce,
            ?duration = duration
        )

    /// <summary>Current settling time in the engine's time unit.</summary>
    member _.SettlingDuration = spring.settlingDuration
    /// <summary>Lower bound for a stretch target in the engine's time unit.</summary>
    member _.MinSettlingDuration = spring.minSettlingDuration

    /// <summary>Samples the normalized easing curve.</summary>
    member _.Ease(progress: float) =
        spring.ease progress

    /// <summary>Changes playback duration and returns this spring.</summary>
    member this.Stretch(duration: float) =
        spring.stretch duration |> ignore
        this

/// <summary>A timer on the anime.js clock.</summary>
type Timer = Fable.Ranvier.Anime.Timer

/// <summary>A Web Animations API animation.</summary>
type WaapiAnimation = Fable.Ranvier.Anime.WAAPIAnimation

/// <summary>The asynchronous result of a completion callback.</summary>
type CompletionResult<'T> = JS.Promise<'T>

/// <summary>Composes typed completion results.</summary>
[<RequireQualifiedAccess>]
module Completion =
    /// <summary>Resolves with the completed handle.</summary>
    let instance (handle: #ICompletionSource) =
        Fable.Ranvier.Anime.Anime.completion handle

    /// <summary>Resolves with the callback result or rejects with its exception.</summary>
    let thenResult (handle: #ICompletionSource) callback =
        Fable.Ranvier.Anime.Anime.thenResult (handle, callback)

    /// <summary>Waits for the callback's promise and propagates its result or rejection.</summary>
    let thenAsync (handle: #ICompletionSource) callback =
        Fable.Ranvier.Anime.Anime.thenAsync (handle, callback)

/// <summary>Inclusive numeric bounds, decimal places, and optional seed for a random draw.</summary>
type RandomOptions =
    {
        Min: float
        Max: float
        Decimals: int
        Seed: float option
    }

    static member Default =
        {
            Min = 0.
            Max = 1.
            Decimals = 0
            Seed = None
        }

module private RandomParameters =
    let create (options: RandomOptions) perTarget =
        Fable.Ranvier.Anime.RandomOptions (
            min = options.Min,
            max = options.Max,
            decimals = options.Decimals,
            ?seed = options.Seed,
            perTarget = perTarget
        )

/// <summary>A reproducible sequence. Draws, per-target callbacks and picks consume it in invocation order.</summary>
type SeededRandom internal (generator: Fable.Ranvier.Anime.RandomGenerator) =
    /// <summary>Draws from this generator. Its creation seed takes precedence over the options seed.</summary>
    member _.Next(options: RandomOptions) : float =
        unbox (generator.next (RandomParameters.create options false))

    /// <summary>Returns a callback that draws each time a target is resolved.</summary>
    member _.PerTarget(options: RandomOptions) : unit -> float =
        unbox (generator.next (RandomParameters.create options true))

    /// <summary>Picks one element using the next draw from this generator.</summary>
    member _.Pick(items: 'T array) : 'T =
        if isNull items || items.Length = 0 then
            invalidArg "items" "Expected a nonempty array."

        Fable.Ranvier.Anime.Utils.randomPick (items, generator)

/// <summary>Random draws and color parsing shared with the native engine.</summary>
[<RequireQualifiedAccess>]
module Utils =
    /// <summary>Creates a generator whose sequence continues across draws, per-target callbacks and picks.</summary>
    let seededRandom (seed: float) =
        SeededRandom (Fable.Ranvier.Anime.Utils.seededRandom seed)

    /// <summary>Returns a callback that draws in target evaluation order. Creating it again resets an explicit seed.</summary>
    let randomPerTarget (options: RandomOptions) : unit -> float =
        unbox (Fable.Ranvier.Anime.Utils.random (RandomParameters.create options true))

    /// <summary>Draws once. The same explicit seed gives the same first value on each call.</summary>
    let randomWith (options: RandomOptions) : float =
        unbox (Fable.Ranvier.Anime.Utils.random (RandomParameters.create options false))

    /// <summary>Parses a CSS color into red, green, blue and alpha.</summary>
    let parseColor (value: string) : float array =
        Fable.Ranvier.Anime.Utils.parseColor value

[<AutoOpen>]
module PortableMuting =
    type Fable.Ranvier.Anime.Timer with
        /// <summary>The runtime mute flag. Callback and tween muting are configured during construction.</summary>
        member this.Muted
            with get () = this.muted
            and set value = this.muted <- value

    type ComposedAnimation with
        /// <summary>The runtime mute flag. Callback and tween muting are configured during construction.</summary>
        member this.Muted
            with get () = (unbox<Fable.Ranvier.Anime.ITickable> this).muted
            and set value = (unbox<Fable.Ranvier.Anime.ITickable> this).muted <- value

    type ComposedTimeline with
        /// <summary>The runtime mute flag. Callback and tween muting are configured during construction.</summary>
        member this.Muted
            with get () = (unbox<Fable.Ranvier.Anime.ITickable> this).muted
            and set value = (unbox<Fable.Ranvier.Anime.ITickable> this).muted <- value

/// <summary>Revert controls shared with native playback handles.</summary>
[<AutoOpen>]
module PortableRevert =
    type Fable.Ranvier.Anime.Timer with
        /// <summary>Restores and cancels the timer. Pass false to preserve its playhead.</summary>
        member this.Revert(seekToStart: bool) =
            this.revert (seekToStart) |> ignore

    type ComposedAnimation with
        /// <summary>Restores the animation's original values and cancels it. Pass false to skip rewinding.</summary>
        member this.Revert(seekToStart: bool) =
            (unbox<Fable.Ranvier.Anime.ITickable> this).revert(seekToStart)
            |> ignore

            this

    type ComposedTimeline with
        /// <summary>Restores timeline children and cancels playback. Pass false to skip rewinding.</summary>
        member this.Revert(seekToStart: bool) =
            (unbox<Fable.Ranvier.Anime.ITickable> this).revert(seekToStart)
            |> ignore

            this

/// <summary>anime.js's easing curves as functions of progress.</summary>
[<RequireQualifiedAccess>]
module Ease =
    [<Import("eases", "animejs")>]
    let private eases: obj = jsNative

    // An entry of anime's table: the curve itself, or, for the power, back and elastic families, its factory called with
    // anime's default parameters. Null for a name the table lacks.
    [<Emit("((e, n) => { const f = typeof n === 'string' && Object.prototype.hasOwnProperty.call(e, n) ? e[n] : null; return !f ? null : /^(in|out|inOut|outIn)(Back|Elastic)?$/.test(n) ? f() : f; })($0, $1)")>]
    let private lookup (table: obj) (name: string) : float -> float = jsNative

    /// <summary>The anime.js curve of that name with its default parameters, such as <c>"outQuad"</c> or <c>"inOutBack"</c>.</summary>
    /// <exception cref="T:System.ArgumentException">The name is not an anime.js easing name.</exception>
    let named (name: string) : float -> float =
        let ease = lookup eases name

        if isNull (box ease) then
            invalidArg "name" "Unknown easing name."

        ease

    /// <summary>A CSS-style cubic Bézier curve through the control points (x1, y1) and (x2, y2).</summary>
    let cubicBezier (x1: float) (y1: float) (x2: float) (y2: float) : float -> float =
        unbox (Fable.Ranvier.Anime.Ease.cubicBezier (x1, y1, x2, y2))

    /// <summary>A staircase of <c>count</c> equal steps; <c>fromStart</c> jumps at the start of each step.</summary>
    /// <exception cref="T:System.ArgumentException"><c>count</c> is zero.</exception>
    let steps (count: uint) (fromStart: bool) : float -> float =
        if count = 0u then
            invalidArg "count" "At least one step is required."

        unbox (Fable.Ranvier.Anime.Ease.steps (int count, fromStart))

/// <summary>Animations and timelines on anime.js's engine.</summary>
[<RequireQualifiedAccess>]
module Anime =
    /// <summary>Animates the properties of the targets, playing at once unless <c>Autoplay</c> is false.</summary>
    let animateTargets (targets: obj array) (specs: PropertySpec array) (options: ComposedAnimationOptions) : ComposedAnimation =
        Fable.Ranvier.Anime.Anime.animate (Fable.Ranvier.Anime.Targets.object targets, unbox (BrowserParams.animation specs options false))
        :> ComposedAnimation

    /// <summary>Animates the properties of the target, playing at once unless <c>Autoplay</c> is false.</summary>
    let animate (target: obj) (specs: PropertySpec array) (options: ComposedAnimationOptions) : ComposedAnimation =
        Fable.Ranvier.Anime.Anime.animate (Fable.Ranvier.Anime.Targets.object target, unbox (BrowserParams.animation specs options false))
        :> ComposedAnimation

    /// <summary>An empty timeline; children are added with <c>Add</c>.</summary>
    let timeline () : ComposedTimeline =
        Fable.Ranvier.Anime.Anime.timeline () :> ComposedTimeline

    /// <summary>Creates a timeline with persistent muting set before its children play.</summary>
    let timelineWithMute (muted: bool) : ComposedTimeline =
        Fable.Ranvier.Anime.Anime.timeline (Fable.Ranvier.Anime.TimelineParams (muted = muted)) :> ComposedTimeline

    /// <summary>Starts a timer with persistent muting set before its first tick.</summary>
    let timerWithMute (duration: float) (muted: bool) : Timer =
        Fable.Ranvier.Anime.Anime.timer (Fable.Ranvier.Anime.TimerParams (duration = duration, muted = muted))

    /// <summary>
    /// Pauses the object at its current values when it is a tickable, or an animatable, whose property animations are
    /// paused; any other revertible is left as it is.
    /// </summary>
    [<Emit("(r => { if (r) { if (typeof r.pause === 'function') r.pause(); else if (r.animations) for (const k in r.animations) r.animations[k].pause(); } })($0)")>]
    let pause (revertible: IRevertible) : unit = jsNative
