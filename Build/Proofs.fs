module Build.Proofs

open System
open System.IO
open System.Text.RegularExpressions
open Ranvier.Build

let root = Directory.GetCurrentDirectory ()
let directory = Path.Combine (root, "proofs")
let project = "Tools/ProofTools.fsproj"

let read name =
    File.ReadAllText(Path.Combine (directory, name)).Replace("\r", "")

let private home = Environment.GetFolderPath Environment.SpecialFolder.UserProfile

let private opamExe =
    let local = Path.Combine (home, ".local/bin/opam")
    if File.Exists local then local else "opam"

let withToolchain command =
    let folder = Path.Combine (home, ".local/gmp")

    if not (Directory.Exists (Path.Combine (folder, "lib"))) then
        command
    else
        [ "CPATH", "include"; "LIBRARY_PATH", "lib"; "LD_LIBRARY_PATH", "lib" ]
        |> List.fold
            (fun result (variable, part) ->
                let existing = Environment.GetEnvironmentVariable variable

                let paths =
                    Path.Combine (folder, part)
                    + (if String.IsNullOrEmpty existing then "" else ":" + existing)

                Cmd.env variable paths result)
            command

let opam program args =
    Cmd.exec
        opamExe
        ([ "exec"; "--switch=ranvier-proofs"; "--"; program ]
         @ args)
    |> withToolchain

let dotnet =
    match Environment.GetEnvironmentVariable ("RANVIER_DOTNET") with
    | null
    | "" ->
        let local = Path.Combine (home, ".dotnet/dotnet")
        if File.Exists local then local else "dotnet"
    | path -> path

let wsl args =
    let distro =
        Environment.GetEnvironmentVariable ("RANVIER_WSL_DISTRO")
        |> Option.ofObj
        |> Option.defaultValue "Ubuntu"

    let inherited =
        Environment.GetEnvironmentVariable "WSLENV"
        |> Option.ofObj
        |> Option.defaultValue ""

    Cmd.exec
        "wsl.exe"
        ([
            "-d"
            distro
            "--cd"
            root
            "--exec"
            "bash"
            "-lc"
            "exec ./build.sh proofs \"$@\""
            "build.sh"
         ]
         @ args)
    |> Cmd.env
        "WSLENV"
        (String.concat
            ":"
            ([ inherited; "PROOFS_BASE_URL"; "RANVIER_DOTNET" ]
             |> List.filter (String.IsNullOrEmpty >> not)))

let linux name args implementation =
    if OperatingSystem.IsWindows () then
        stage name { wsl (name :: args) }
    else
        implementation

let compile =
    stage "compile Rocq theories" {
        opam "rocq" [ "makefile"; "-f"; "_CoqProject"; "-o"; "Makefile.rocq" ]
        opam "make" [ "-f"; "Makefile.rocq"; "-j" + string Environment.ProcessorCount ]
    }

let differential count seed =
    proc {
        let work =
            Path.Combine (directory, "differential", ".run." + Guid.NewGuid().ToString("N"))

        Directory.CreateDirectory (work) |> ignore

        try
            for file in [ "engine.ml"; "engine.mli"; "driver.ml" ] do
                File.Copy (Path.Combine (directory, "differential", file), Path.Combine (work, file))

            let compiler =
                Environment.GetEnvironmentVariable("PATH").Split(Path.PathSeparator)
                |> Array.exists (fun path -> File.Exists (Path.Combine (path, "ocamlopt")))

            let invokeCompiler = if compiler then Cmd.exec "ocamlopt" else opam "ocamlopt"

            do!
                invokeCompiler [ "-w"; "-a"; "engine.mli"; "engine.ml"; "driver.ml"; "-o"; "driver" ]
                |> Cmd.workdir work
                |> Proc.run

            do!
                Cmd.exec
                    dotnet
                    [
                        "run"
                        "--project"
                        project
                        "-c"
                        "Release"
                        "--"
                        "generate"
                        string count
                        string seed
                        Path.GetRelativePath (directory, work)
                    ]
                |> Proc.run

            let programs =
                File.ReadAllText(Path.Combine (work, "programs.txt")).Replace("\r", "")

            let! actual =
                Cmd.exec (Path.Combine (work, "driver")) []
                |> Cmd.stdinText programs
                |> Proc.lines

            let expected = File.ReadAllLines (Path.Combine (work, "fsharp.txt"))
            let output = actual

            if output.Length <> expected.Length then
                failwith "The reference and implementation produced different row counts."

            for index in 0 .. expected.Length - 1 do
                if expected[index] <> output[index] then
                    let program = programs.Split('\n')[index]

                    failwith (
                        "Mismatch at seed "
                        + string seed
                        + ", program "
                        + string index
                        + "\n"
                        + program
                        + "\nF#: "
                        + expected[index]
                        + "\nRocq: "
                        + output[index]
                    )

            let! ctx = Proc.context

            ctx.WriteLine (
                "Matched "
                + string output.Length
                + " differential programs at seed "
                + string seed
            )
        finally
            Directory.Delete (work, true)
    }

let comments () =
    for file in File.ReadLines (Path.Combine (directory, "_CoqProject")) do
        if
            file.StartsWith ("theories/", StringComparison.Ordinal)
            && file.EndsWith (".v", StringComparison.Ordinal)
        then
            let lines = File.ReadAllLines (Path.Combine (directory, file))

            for index in 0 .. lines.Length - 1 do
                let declaration =
                    Regex.Match (lines[index], @"^\s*(?:Theorem|Corollary)\s+([A-Za-z0-9_']+)")

                if declaration.Success then
                    let mutable k = index - 1

                    if
                        k < 0
                        || not (lines[k].TrimEnd().EndsWith("*)", StringComparison.Ordinal))
                    then
                        failwith (
                            "Missing documentation for "
                            + declaration.Groups[1].Value
                        )

                    while k >= 0
                          && not (lines[k].TrimStart().StartsWith("(*", StringComparison.Ordinal)) do
                        k <- k - 1

                    if
                        k < 0
                        || not (lines[k].TrimStart().StartsWith("(**md", StringComparison.Ordinal))
                    then
                        failwith (
                            "Missing Markdown comment for "
                            + declaration.Groups[1].Value
                        )

                    let title = lines[k].TrimStart().Substring(5).Trim()
                    let first = if title = "" then lines[k + 1].Trim() else title

                    if not (Regex.IsMatch (first, @"^\*\*(.+)\*\*\s*$")) then
                        failwith ("Missing title for " + declaration.Groups[1].Value)

let audit =
    stage "check" {
        workdir directory
        compile

        proc {
            let! assumptions =
                opam "rocq" [ "compile"; "-Q"; "theories"; "RanvierAnime"; "theories/Audit.v" ]
                |> Proc.lines

            let expected =
                Regex.Matches(read "theories/Audit.v", @"(?m)^\s*Print Assumptions ").Count

            let closed =
                assumptions
                |> Array.filter (fun s -> s.StartsWith ("Closed under the global context", StringComparison.Ordinal))
                |> Array.length

            if
                closed <> expected
                || assumptions
                   |> Array.exists (fun s -> s.StartsWith ("Axioms:", StringComparison.Ordinal))
            then
                failwith "Unclosed or missing proof obligations"

            let forbidden =
                Regex (@"(?<![A-Za-z0-9_'])(?:Admitted|admit|give_up|Admit\s+Obligations|Axioms?)(?![A-Za-z0-9_'])")

            let parameters =
                Regex (
                    @"^\s*(?:(?:#\[[^\]]*\]|Local|Global|Program|Polymorphic|Monomorphic|Private|Cumulative|NonCumulative)\s*)*(?:Parameters?|Conjectures?)(?![A-Za-z0-9_'])"
                )

            let files =
                Directory.GetFiles (Path.Combine (directory, "theories"), "*.v", SearchOption.AllDirectories)

            if Array.isEmpty files then
                failwith "No theories to audit"

            for file in files do
                for line in File.ReadLines file do
                    if forbidden.IsMatch line || parameters.IsMatch line then
                        failwith ("Unproved declaration in " + file + ": " + line)

            let fixtures = read "theories/Conformance/Expected.v"
            let checks = read "theories/Conformance/Check.v"
            let names = Regex.Matches (fixtures, @"(?m)^Definition exp_(\w+) ")

            if names.Count = 0 then
                failwith "Expected.v defines no scenarios"

            for m in names do
                let n = m.Groups[1].Value

                if
                    not (
                        Regex.IsMatch (checks, "(?m)^Example check_" + n + "( |$)")
                        && Regex.IsMatch (checks, "(?m)exp_" + n + @"\.$")
                    )
                then
                    failwith ("Missing conformance check for " + n)

            let output =
                Path.Combine (directory, "conformance", ".Expected." + Guid.NewGuid().ToString("N"))

            try
                do!
                    Cmd.exec
                        dotnet
                        [
                            "run"
                            "--project"
                            project
                            "-c"
                            "Release"
                            "--"
                            "scenarios"
                            Path.GetRelativePath (directory, output)
                        ]
                    |> Proc.run

                if
                    File.ReadAllText(output).Replace("\r", "")
                    <> fixtures
                then
                    failwith "Expected.v differs from regenerated scenarios"
            finally
                File.Delete output

            for name in [ "engine.mli"; "engine.ml" ] do
                if read name <> read ("differential/" + name) then
                    failwith ("Differential extraction differs for " + name)

            do! differential 400 1
        }
    }

let commands =
    command "proofs" {
        command "exec" {
            stage "run a program in the proof toolchain" {
                let! program = Arg.string "program"
                and! args = Arg.strings "args"
                workdir directory

                if OperatingSystem.IsWindows () then
                    wsl ("exec" :: program :: "--" :: args)
                else
                    opam program args
            }
        }

        command "build" {
            linux
                "build"
                []
                (stage "build" {
                    workdir directory
                    compile
                })
        }

        command "check" { linux "check" [] audit }
        command "comments" { stage "check theorem comments" { proc { comments () } } }

        command "differential" {
            stage "differential" {
                let! count = Opt.int "--count" |> Opt.def 400
                and! seed = Opt.int "--seed" |> Opt.def 1
                workdir directory

                if OperatingSystem.IsWindows () then
                    wsl [ "differential"; "--count"; string count; "--seed"; string seed ]
                else
                    differential count seed
            }
        }

        command "site" {
            linux
                "site"
                []
                (stage "site" {
                    workdir directory
                    compile
                    proc { comments () }

                    stage "capture and publish documentation" {
                        workdir "site"

                        proc {
                            Directory.CreateDirectory (Path.Combine (directory, "site", ".work"))
                            |> ignore
                        }

                        Cmd.exec dotnet [ "build"; "-c"; "Release"; "--nologo"; "-v"; "q" ]

                        Cmd.exec
                            dotnet
                            [
                                "run"
                                "-c"
                                "Release"
                                "--no-build"
                                "--"
                                "rocq-capture"
                                "--rocq"
                                (if dotnet.EndsWith (".exe", StringComparison.OrdinalIgnoreCase) then
                                     "wsl.exe -d "
                                     + (Environment.GetEnvironmentVariable ("WSL_DISTRO_NAME")
                                        |> Option.ofObj
                                        |> Option.defaultValue "Ubuntu")
                                     + " -- "
                                     + opamExe
                                     + " exec --switch=ranvier-proofs -- rocq"
                                 else
                                     opamExe + " exec --switch=ranvier-proofs -- rocq")
                                "--out"
                                ".work/facts.json"
                            ]

                        Cmd.exec dotnet [ "run"; "-c"; "Release"; "--no-build"; "--"; "build"; "--strict" ]
                    }
                })
        }
    }
