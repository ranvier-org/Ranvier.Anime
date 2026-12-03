module Build.Release

open System
open System.IO
open Ranvier.Build

let commands =
    command "publish-artifacts" {
        stage "validate and publish the downloaded packages" {
            let! directory = Opt.string "--directory" |> Opt.def "bin"
            and! dry = Opt.flag "--dry-run"

            proc {
                let! ctx = Proc.context
                let folder = Path.GetFullPath (directory, ctx.WorkDir)

                let files =
                    Directory.GetFiles (folder, "*.nupkg", SearchOption.TopDirectoryOnly)
                    |> Array.map (fun f -> Path.GetRelativePath (folder, f))
                    |> Array.sort
                    |> List.ofArray

                if files.IsEmpty then
                    failwith ("No package artifacts in " + folder)

                let expected = ResizeArray<string>()

                for id in [ "Fable.Ranvier.Anime"; "Ranvier.Anime" ] do
                    let! version =
                        cmd $"dotnet msbuild src/{id}/{id}.fsproj -getProperty:Version"
                        |> Proc.text

                    for suffix in [ ""; ".Traced" ] do
                        expected.Add (id + suffix + "." + version.Trim () + ".nupkg")

                let expected = List.ofSeq expected

                if List.sort expected <> files then
                    failwith ("Unexpected packages: " + String.concat ", " files)

                for file in expected do
                    if dry then
                        ctx.WriteLine file
                    else
                        let key = Environment.GetEnvironmentVariable "NUGET_API_KEY"

                        if String.IsNullOrWhiteSpace key then
                            failwith "NUGET_API_KEY is required for publishing."

                        do!
                            Cmd.exec
                                "dotnet"
                                [
                                    "nuget"
                                    "push"
                                    Path.Combine (folder, file)
                                    "--source"
                                    "https://api.nuget.org/v3/index.json"
                                    "--skip-duplicate"
                                    "--api-key"
                                ]
                            |> Cmd.secretArg key
                            |> Proc.run
            }
        }
    }
