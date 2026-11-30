module Ranvier.Anime.Tests.MotionSlotTests

open Expecto
open Ranvier
open Ranvier.Anime
open Ranvier.View.Anime

let private tickable onCancel =
    let mutable cancels = 0
    let handle =
        { new ITickable with
            member _.Completed = false
            member _.Cancelled = cancels > 0
            member _.Cancel() =
                cancels <- cancels + 1
                if cancels = 1 then onCancel ()
            member _.Pause() = ()
            member _.Complete() = ()
            member _.WhenCompleted _ = ()
            member _.Revert() = () }
    handle, (fun () -> cancels)

let tests =
    testCase "MotionSlot preserves ownership across nested cancellation, replacement, stop and disposal"
    <| fun _ ->
        let expect message condition = Expect.isTrue condition message
        use graph = new Graph()
        use active = graph.Activate()
        let owner, slot = Api.createRoot(fun owner -> owner, Motion.slot ())
        use lease = owner
        let inner, innerCancels = tickable ignore
        let outer, outerCancels = tickable ignore
        let previous, previousCancels = tickable (fun () -> slot.Play(fun () -> inner))
        slot.Play(fun () -> previous)
        slot.Play(fun () -> failwith "a play superseded during cancellation must skip its factory")
        expect "cancellation transfers ownership to the nested play" (previousCancels () = 1 && obj.ReferenceEquals(slot.Running, inner))
        slot.Play(fun () ->
            slot.Stop()
            outer)
        expect "stop during a factory rejects its result" (innerCancels () = 1 && outerCancels () = 1 && isNull slot.Running)

        let interrupted, interruptedCancels = tickable ignore
        slot.Play(fun () ->
            slot.Play(fun () -> interrupted)
            slot.Stop()
            interrupted)
        expect "returning an already cancelled result does not cancel it again" (isNull slot.Running && interruptedCancels () = 1)

        let winner, winnerCancels = tickable ignore
        slot.Play(fun () ->
            slot.Play(fun () -> winner)
            winner)
        expect "returning the nested winner keeps it live" (obj.ReferenceEquals(slot.Running, winner) && winnerCancels () = 0)
        let rejected, rejectedCancels = tickable ignore
        slot.Play(fun () ->
            owner.Dispose()
            rejected)
        slot.Stop()
        slot.Play(fun () -> failwith "a disposed owner must skip the factory")
        expect "disposal during a factory cancels its result once" (winnerCancels () = 1 && rejectedCancels () = 1 && isNull slot.Running)
