module RuntimeChecks

open Fable.Core
open Fable.Ranvier.Anime

let animate target muted =
    Anime.animate (Targets.object target, Anim (x = 100, duration = 100, ease = Ease.linear, autoplay = false, muted = muted))

let getMuted (tickable: ITickable) =
    tickable.muted

let setMuted (tickable: ITickable) value =
    tickable.muted <- value

let timer muted =
    Anime.timer (TimerParams (duration = 100, autoplay = false, muted = muted))

let timeline () =
    Anime.timeline (TimelineParams (autoplay = false))

let mutedDefaults target =
    let timeline =
        Anime.timeline (TimelineParams (autoplay = false, defaults = Anim (muted = true)))

    timeline.add (Targets.object target, Anim (x = 100, duration = 100))

let mutedTween target =
    let tween = Value.tween (``to`` = 100, muted = true)
    Anime.animate (Targets.object target, Anim (x = tween, y = 100, duration = 100, autoplay = false))

let call (timeline: Timeline) muted callback =
    timeline.call (TimelineCall (callback, id = "cue", muted = muted), At.ms 40.)

let sync (timeline: Timeline) (child: ITickable) =
    timeline.sync (TimelineSync (child, id = "synced", muted = false), At.ms 50.)

let syncMany (timeline: Timeline) (children: ITickable array) =
    timeline.sync (children, At.stagger (Value.stagger (100)))

let spring duration =
    (Anime.spring (bounce = 0.5)).stretch duration

let version = Anime.version

let irregular seed =
    Ease.irregular (length = 8, randomness = 0.8, seed = seed)

let color value =
    Utils.parseColor value

let randomValue seed =
    Utils.random (RandomOptions (min = 10., max = 100., decimals = 2, seed = seed, perTarget = true))

let pick seed (values: string array) =
    Utils.randomPick (values, Utils.seededRandom seed)

let result (timer: Timer) =
    Anime.thenResult (timer, fun finished -> finished.duration)

let asyncResult (timer: Timer) =
    Anime.thenAsync (timer, fun _ -> JS.Constructors.Promise.resolve "done")

let failure (timer: Timer) =
    Anime.thenResult (timer, fun _ -> failwith "boom": int)

let waapiCompletion (animation: WAAPIAnimation) =
    Waapi.completion animation

let delta (timer: Timer) =
    Engine.settings.deltaTime, timer.deltaTime

let step timestamp =
    Testing.stepAt timestamp
