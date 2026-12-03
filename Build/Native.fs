module Build.Native

open System
open System.IO
open Ranvier.Build
open Ranvier.Build.Recipes

let root = Directory.GetCurrentDirectory ()
let cache = Path.Combine (root, "artifacts", "nuget-packages")
let artifacts = Path.Combine (root, "artifacts", "native")
let smoke = "tests/Ranvier.Anime.NativeSmoke/Ranvier.Anime.NativeSmoke.fsproj"
let css = "tests/Ranvier.Anime.CssAotProbe/Ranvier.Anime.CssAotProbe.fsproj"

let npm args =
    if OperatingSystem.IsWindows () then
        Cmd.exec "cmd.exe" ([ "/d"; "/c"; "npm" ] @ args)
    else
        Cmd.exec "npm" args

let config = Dotnet.Opts.configuration

let settings cfg aot =
    [
        "-p:Configuration=" + cfg
        "-p:NativeSmokeAot="
        + (if aot then "true" else "false")
        "--artifacts-path"
        artifacts
    ]

let restore =
    stage "restore portable solution" {
        let! cfg = config
        env "NUGET_PACKAGES" cache
        cmd $"dotnet restore Ranvier.Anime.slnx -p:Configuration={cfg} --configfile nuget.config"
    }

let build =
    stage "build portable solution" {
        let! cfg = config
        and! rebuild = Opt.flag "--rebuild"
        env "NUGET_PACKAGES" cache
        let extra = if rebuild then [ "--no-incremental" ] else []
        cmd $"dotnet build Ranvier.Anime.slnx -c {cfg} --no-restore {extra}"
    }

let tests =
    stage "run portable tests" {
        let! cfg = config
        env "NUGET_PACKAGES" cache
        cmd $"dotnet run --project tests/Ranvier.Anime.Tests -c {cfg} --no-build -- --summary --sequenced"
    }

let nativeRestore aot =
    stage "restore native projects" {
        let! cfg = config
        env "NUGET_PACKAGES" cache
        cmd $"dotnet restore Ranvier.Anime.Native.slnx -r win-x64 {settings cfg aot} --configfile nuget.config"
    }

let publish project destination logPrefix =
    stage "publish and inspect native compiler diagnostics" {
        let! cfg = config
        env "NUGET_PACKAGES" cache
        let log = Path.Combine (artifacts, logPrefix + "-" + cfg + ".log")
        let output = Path.Combine (artifacts, destination, cfg)
        cmd $"dotnet publish {project} -c {cfg} -r win-x64 --no-restore -o {output} -flp:logfile={log};verbosity=normal {settings cfg true}"

        proc {
            let failures =
                File.ReadLines (log)
                |> Seq.filter (fun line -> line.Contains ("will always throw", StringComparison.OrdinalIgnoreCase))
                |> Seq.toList

            if not failures.IsEmpty then
                failwith (String.concat Environment.NewLine failures)
        }
    }

let commands scripts =
    command "native" {
        description "Native smoke host, legacy portable suite and upstream reference tools"
        command "restore" { restore }

        command "build" {
            restore
            build
        }

        command "test" {
            restore
            build
            tests
        }

        command "audit" {
            stage "audit XML documentation" {
                let! script = Opt.string "--script"
                cmd $"dotnet fsi {script} --check src tests"
            }
        }

        command "native-build" {
            nativeRestore false

            stage "build smoke host" {
                let! cfg = config
                env "NUGET_PACKAGES" cache
                cmd $"dotnet build {smoke} -c {cfg} -r win-x64 --no-restore {settings cfg false}"
            }
        }

        command "native-run" {
            stage "run native smoke host" {
                let! cfg = config
                and! aot = Opt.flag "--aot"

                let output =
                    if aot then
                        Path.Combine (artifacts, "publish", cfg)
                    else
                        Path.Combine (artifacts, "bin", "Ranvier.Anime.NativeSmoke", cfg.ToLowerInvariant () + "_win-x64")

                workdir output
                Cmd.exec (Path.Combine (output, "Ranvier.Anime.NativeSmoke.exe")) (if aot then [ "--require-aot" ] else [])
            }
        }

        command "native-publish" {
            nativeRestore true
            publish smoke "publish" "publish"
        }

        command "css-aot-probe" {
            nativeRestore true
            publish css "css-probe" "css-probe"
        }

        command "motion-example" {
            stage "hidden Motion example" {
                let! cfg = config
                cmd $"dotnet run --project examples/Ranvier.Motion.Native/Ranvier.Motion.Native.fsproj -c {cfg} -- smoke"
            }
        }

        command "browser" {
            stage "browser Motion parts" {
                workdir "tests/Ranvier.View.Anime.Browser"
                env "NUGET_PACKAGES" cache
                npm [ "ci"; "--no-audit"; "--no-fund" ]
                npm [ "test" ]
            }
        }

        command "css-metadata" {
            stage "matched native CSS metadata" {
                let! source = Opt.string "--source" |> Opt.def "C:/wk/src"
                and! check = Opt.flag "--check"
                let flags = if check then [ "--check" ] else []
                cmd $"node tools/css-metadata.mjs --source {source} {flags}"
            }
        }

        command "reference" {
            stage "upstream reference fixtures" {
                let! prefix = Opt.string "--only" |> Opt.def ""
                env "RANVIER_ANIME_ROOT" root

                let chosen =
                    scripts
                    |> List.filter (fun (name: string, _) -> name.StartsWith (prefix, StringComparison.OrdinalIgnoreCase))

                proc {
                    if chosen.IsEmpty then
                        invalidArg "--only" ("No oracle starts with " + prefix)

                    for name, args in chosen do
                        do!
                            Cmd.exec "node" (("tools/" + name) :: args)
                            |> Proc.run
                }
            }
        }
    }
