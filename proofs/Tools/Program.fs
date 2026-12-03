module ProofTools

[<EntryPoint>]
let main argv =
    match argv with
    | [| "generate"; count; seed; dir |] -> Generate.generate [|count;seed;dir|]
    | [| "scenarios"; path |] -> Scenarios.generate path
    | [| "color-benchmark" |] -> ColorBench.run ()
    | [| "stagger-benchmark" |] -> StaggerBench.run ()
    | _ -> invalidArg "argv" "Expected generate, scenarios or a benchmark"
    0
