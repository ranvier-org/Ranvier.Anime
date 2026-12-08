module Build.Program

open System
open System.IO
open Ranvier.Build
open Ranvier.Build.Recipes
open Ranvier.Build.Tui

module Spec =
    let root = Directory.GetCurrentDirectory ()

    /// The packed libraries in dependency order. Each packs untraced and again as its `.Traced` package.
    let sources =
        [
            "src/Ranvier.Anime/Ranvier.Anime.fsproj"
            "src/Fable.Ranvier.Anime/Fable.Ranvier.Anime.fsproj"
        ]

    /// External Ranvier packages checked for matching traced and untraced ids.
    let externalPackages =
        [
            "Ranvier"
            "Ranvier.Dom"
            "Ranvier.Css"
            "Ranvier.Css.Core"
            "Ranvier.Css.Dom"
        ]

    let groups = [ "all"; "native"; "bindings"; "workflows" ]

    /// The native port's sources keep the port's own layout; Fantomas formats the rest.
    let unformatted =
        [
            "src/Ranvier.Anime/"
            "src/Ranvier.View.Anime/"
            "tests/Ranvier.Anime."
            "tests/Ranvier.View.Anime.Browser/"
            "tests/Portable/"
            "examples/"
            "proofs/"
            "benchmarks/"
            ".SageFs/"
        ]

let private referenceScripts =
    [
        "reference.mjs", []
        "timer-controls.mjs", []
        "animation-playback.mjs", []
        "timeline-playback.mjs", []
        "timeline-playback-ease-reference.mjs", []
        "easing-curves.mjs", []
        "value-interpolation.mjs", []
        "unit-conversion.mjs", []
        "animatable.mjs", []
        "keyframes.mjs", []
        "keyframes.mjs", [ "--playback" ]
        "keyframes.mjs", [ "--inputs" ]
        "keyframes.mjs", [ "--computed" ]
        "keyframe-css.mjs", []
        "keyframe-sequences.mjs", []
        "timeline-keyframes.mjs", []
        "timeline-css-keyframes.mjs", []
        "timeline-mixed-keyframes.mjs", []
        "timeline-revert.mjs", []
        "scope-reference.mjs", []
        "scope-clock-defaults-reference.mjs", []
        "scope-animation-defaults-reference.mjs", []
        "engine-reference.mjs", []
        "engine-roots-reference.mjs", []
        "engine-quiescence-reference.mjs", []
        "engine-idle-phase-reference.mjs", []
        "transform-reference.mjs", []
        "svg-reference.mjs", []
        "scroll-reference.mjs", []
        "scroll-construction-reference.mjs", []
        "scroll-debug-reference.mjs", []
        "draggable-reference.mjs", []
        "inline-reference.mjs", []
        "release-reference.mjs", []
        "layout-reference.mjs", []
    ]


module Stages =
    let restoreTools = Dotnet.Stages.restoreToolsIsolated Spec.root

    let restore =
        Dotnet.Stages.restore
            {
                Root = Spec.root
                Solution = "Ranvier.Anime.slnx"
                IsolateTools = true
            }

    let build =
        Dotnet.Stages.build
            {
                Projects = Spec.sources
                ExtraArgs = [ "-m:1"; "--no-restore" ]
            }

    let buildSolution =
        stage "build solution" {
            let! cfg = Dotnet.Opts.configuration
            cmd $"dotnet build Ranvier.Anime.slnx -c {cfg} --no-restore"
        }

    let formatWith (check: Input<bool>) =
        stage "format tracked sources" {
            let! dry = check

            proc {
                let! files = cmd $"git ls-files *.fs *.fsx" |> Proc.lines
                let flags = if dry then [ "--check" ] else []

                let paths =
                    files
                    |> Seq.filter (fun f ->
                        not (
                            Spec.unformatted
                            |> List.exists (fun prefix -> f.StartsWith (prefix, StringComparison.Ordinal))
                        ))
                    |> Seq.toList

                for batch in List.chunkBySize 150 paths do
                    do! cmd $"dotnet fantomas {batch} {flags}" |> Proc.run
            }
        }

    let format = formatWith Dotnet.Opts.dryFormat

    let group =
        Opt.choices "--group" (Spec.groups |> List.map (fun g -> g, g))
        |> Opt.def "all"

    let testsWith (group: Input<string>) =
        stage "checks" {
            let! g = group
            and! cfg = Dotnet.Opts.configuration
            and! quick = Dotnet.Opts.quick

            stage "native group" {
                when' (g = "native" || g = "all")
                cmd $"dotnet run --project tests/Ranvier.Anime.Tests -c {cfg} --no-build -- --summary --sequenced"
            }

            stage "bindings group" {
                when' (g = "bindings" || g = "all")
                workdir "tests/Fable.Ranvier.Anime.Tests"

                stage "install browser dependencies" {
                    when' (not quick)
                    Native.npm [ "ci" ]
                    cmd $"node ../../tools/install-chromium.mjs"
                }

                Native.npm [ "test" ]
                Native.npm [ "run"; "test:browser" ]
            }

            stage "workflows group" {
                when' (g = "workflows" || g = "all")
                cmd $"node --test .github/scripts/contrib.test.cjs .github/scripts/packages.test.cjs"
                let python = if OperatingSystem.IsWindows () then "python" else "python3"
                Versioning.checks
                Cmd.exec python [ "-I"; ".github/scripts/check_versioning.py" ]
            }
        }
        |> Stage.whenNot Dotnet.Opts.skipTests "--skip-tests enabled"

    let tests = testsWith group
    let allTests = testsWith (Input.ret "all")

    let pack =
        stage "pack both library families" {
            let! cfg = Dotnet.Opts.configuration

            proc {
                let dir = Path.Combine (Spec.root, "bin")

                if Directory.Exists dir then
                    for pat in [ "*.nupkg"; "*.snupkg" ] do
                        for path in Directory.GetFiles (dir, pat) do
                            File.Delete path
            }

            for trace in [ "false"; "true" ] do
                for project in Spec.sources do
                    cmd $"dotnet pack {project} -c {cfg} -p:RanvierTrace={trace} -m:1 -o bin"

            cmd $"node .github/scripts/packages.cjs bin src --external {Spec.externalPackages}"
        }

    let publish =
        Cohort.Stages.nugetPush
            {
                Glob = "bin/*.nupkg"
                SourceUrl = "https://api.nuget.org/v3/index.json"
            }

    let local =
        stage "configure sibling checkouts" {
            let! path =
                Opt.string "--ranvier-root"
                |> Opt.def "../Ranvier"

            and! withCss = Opt.flag "--with-css"

            and! cssPath =
                Opt.string "--ranvier-css-root"
                |> Opt.def "../Ranvier.Css"

            let root = Path.GetFullPath (path, Spec.root)
            let cssRoot = Path.GetFullPath (cssPath, Spec.root)

            stage "clone Ranvier if missing" {
                when' (not (Directory.Exists root))
                cmd $"git clone https://github.com/ranvier-org/Ranvier.NET.git {root}"
            }

            stage "clone CSS if missing" {
                when' (withCss && not (Directory.Exists cssRoot))
                cmd $"git clone https://github.com/ranvier-org/Ranvier.Css.NET.git {cssRoot}"
            }

            proc {
                if not (File.Exists (Path.Combine (root, "src/Ranvier/Ranvier.fsproj"))) then
                    invalidArg "--ranvier-root" "Expected a Ranvier checkout."

                if
                    withCss
                    && not (File.Exists (Path.Combine (cssRoot, "src/Ranvier.Css/Ranvier.Css.fsproj")))
                then
                    invalidArg "--ranvier-css-root" "Expected a Ranvier.Css checkout."

                let escape (s: string) =
                    Security.SecurityElement.Escape s

                let css =
                    if withCss then
                        $"<UseLocalRanvierCss>true</UseLocalRanvierCss><RanvierCssRoot>{escape cssRoot}</RanvierCssRoot>"
                    else
                        ""

                File.WriteAllText (
                    Path.Combine (Spec.root, "Local.Build.props"),
                    $"<Project><PropertyGroup><UseLocalRanvier>true</UseLocalRanvier><RanvierRoot>{escape root}</RanvierRoot>{css}</PropertyGroup></Project>"
                )
            }
        }

    let packages =
        stage "configure published packages" {
            proc {
                File.WriteAllText (
                    Path.Combine (Spec.root, "Local.Build.props"),
                    "<Project><PropertyGroup><UseLocalRanvier>false</UseLocalRanvier><UseLocalRanvierCss>false</UseLocalRanvierCss></PropertyGroup></Project>"
                )
            }
        }

    let docs =
        stage "documentation" {
            let! watching = Opt.flag "--watch"
            let mode = if watching then "watch" else "build"
            cmd $"dotnet run --project docs/docs.fsproj -- {mode}"
        }

[<EntryPoint>]
let main argv =
    runCli argv {
        cliName "build.sh"
        tui
        Release.commands

        command "check" {
            let solutions = [ "Ranvier.Anime.slnx"; "Ranvier.Anime.Native.slnx" ]

            stage "restore the solution project assets for this host" {
                for solution in solutions do
                    cmd $"dotnet restore {solution}"
            }

            stage "check the managed and native solution projects with rfs" {
                proc {
                    let projects =
                        solutions
                        |> Seq.collect (fun solution ->
                            System.Xml.Linq.XDocument.Load(solution).Descendants(System.Xml.Linq.XName.Get "Project")
                            |> Seq.map (fun project -> project.Attribute(System.Xml.Linq.XName.Get "Path").Value))
                        |> Seq.distinct
                        |> String.concat ";"
                    // A daemon started by an editor can have a different project selection.
                    let membership =
                        System.Security.Cryptography.SHA256.HashData (System.Text.Encoding.UTF8.GetBytes projects)

                    let state =
                        Path.Combine (Spec.root, ".artifacts", "rfs", Convert.ToHexString membership)

                    let rfs = if OperatingSystem.IsWindows () then "rfs.exe" else "rfs"

                    do!
                        Cmd.exec rfs [ "check"; "--workspace"; Spec.root; "--fail-on-error" ]
                        |> Cmd.env "RFS_PROJECTS" projects
                        |> Cmd.env "RFS_STATE_DIR" state
                        |> Proc.run
                }
            }
        }

        Native.commands referenceScripts
        Proofs.commands
        command "versioning-tests" { Versioning.checks }

        command "color-contracts" {
            stage "check perceptual color contracts" {
                let! traced = Opt.flag "--traced"
                let mode = if traced then "true" else "false"
                cmd $"dotnet run --project tests/Ranvier.Anime.Tests -c Release -f net10.0 -p:RanvierTrace={mode} -- --filter-test-list Perceptual"
            }
        }

        command "color-benchmark" { stage "time color interpolation" { cmd $"dotnet run -c Release --project proofs/Tools -- color-benchmark" } }
        command "stagger-benchmark" { stage "time stagger evaluation" { cmd $"dotnet run -c Release --project proofs/Tools -- stagger-benchmark" } }
        description "Ranvier.Anime development, validation and releases"
        workdir Spec.root

        command "tools" {
            description "Restore pinned tools individually to avoid SDK tool-metadata collisions on fresh runners"
            Stages.restoreTools
        }

        command "dev" {
            description "Switch between published and sibling Ranvier references"

            command "local" {
                description "Clone Ranvier if missing and configure local project references (--with-css for Ranvier.Css too)"

                Stages.local
                Stages.restore
            }

            command "packages" {
                description "Switch back to pinned published Ranvier and Ranvier.Css dependencies"

                Stages.packages
                Stages.restore
            }
        }

        command "build" {
            description "Build the whole solution"

            Stages.restore
            Stages.buildSolution
        }

        command "test" {
            alias "tests"
            description "Run the checks; --group selects a CI shard (default: all)"

            Stages.restore
            Stages.buildSolution
            Stages.tests
        }

        command "ci" {
            description "Run every CI gate locally and pack the validated libraries"

            Stages.restore
            Stages.format
            Stages.buildSolution
            Stages.allTests
            Stages.build
            Stages.pack
        }

        command "format" {
            description "Format tracked F# sources (--dry-format to check)"

            Stages.restore
            Stages.format
        }

        command "pack" {
            description "Build and pack the libraries untraced and traced, with Fable sources"

            Stages.restore
            Stages.build
            Stages.pack
        }

        command "publish" {
            description "Validate every gate and publish (--dry-publish to skip upload)"

            Stages.restore
            Stages.buildSolution
            Stages.allTests
            Stages.build
            Stages.pack
            Stages.publish
        }

        command "docs" {
            description "Build the documentation (--watch to serve it)"

            Stages.restore
            Stages.docs
        }

        command "bump" {
            description "Calculate release versions with ShipIt in local mode"
            ShipIt.Stages.bumpLocal Spec.root
        }

        ShipIt.Commands.shipit Spec.root
    }
