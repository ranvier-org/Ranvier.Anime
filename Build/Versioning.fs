module Build.Versioning

open System
open System.IO
open Ranvier.Build

let private sha = System.String ('c', 40)

let private project version =
    $"<Project><PropertyGroup><PackageId>A</PackageId><Version>{version}</Version></PropertyGroup></Project>\n"

let private updater path =
    $"  - regex:\n      file: {path}\n      pattern: (?<=<Version>)[^<]+(?=</Version>)\n"

let private changelog version updaters =
    $"---\nlast_commit_released: {sha}\nupdaters:\n{updaters}---\n\n# Changelog\n\n## {version} - 2026-11-09\n\n## 0.1.0\n"

let private version = "0.1.1-rc.1"
let private log = changelog version (updater "A.fsproj")
let private projectPath = "src/A/A.fsproj"
let private changePath = "src/A/CHANGELOG.md"

let private release next =
    [
        projectPath, Some (project next)
        changePath, Some (changelog next (updater "A.fsproj"))
    ]

let private reference value =
    ("src/B/B.csproj", Some $"<Project><ItemGroup><PackageReference Include=\"A\" Version=\"{value}\" /></ItemGroup></Project>\n")

let private pr branch author title =
    [
        "--base"
        "HEAD~1"
        "--head-ref"
        branch
        "--author"
        author
        "--title"
        title
    ]

let private normal = pr "fix/thing" "someone" "fix: thing"

let private shared v =
    [
        "src/B/B.fsproj", Some (project v)
        changePath, Some (changelog version (updater "A.fsproj" + updater "../B/B.fsproj"))
    ]

let private code = [ "src/A/Code.fs", Some "module A\n" ]

let private cases =
    [
        "matching changelog", [], [], None
        "ahead of changelog", [ projectPath, Some (project "0.1.1-rc.2") ], [], Some version
        "absent changelog", [ changePath, None ], [], Some "CHANGELOG.md"
        "CRLF changelog", [ changePath, Some (log.Replace ("\n", "\r\n")) ], [], Some "heading"
        "absent baseline", [ changePath, Some (log.Replace ("last_commit_released: " + sha + "\n", "")) ], [], Some "last_commit_released"
        "mismatched updater", [ changePath, Some (log.Replace ("file: A.fsproj", "file: B.fsproj")) ], [], Some "updater"
        "XML updater",
        [
            changePath, Some (changelog version "  - xml:\n      file: A.fsproj\n      selector: /Project/PropertyGroup/Version\n")
        ],
        [],
        Some "xml"
        "shared changelog", shared version, [], None
        "shared mismatched version", shared "0.1.0", [], Some "src/B/B.fsproj"
        "literal sibling version", [ reference "[0.1.1-rc.1]" ], [], Some "src/B/B.csproj"
        "property sibling version", [ reference "[$(AVersion)]" ], [], None
        "manual version bump", release "0.1.1-rc.2", normal, Some projectPath
        "misnamed release branch", release "0.1.1-rc.2", pr "release/main" "someone" "fix: thing", Some projectPath
        "ShipIt release", release "0.1.1-rc.2", pr "release/main" "github-actions[bot]" "chore: release multiple projects", None
        "no version change", code, normal, None
        "new package version",
        [
            "src/B/A.fsproj", Some (project "0.1.0-rc.1")
            "src/B/CHANGELOG.md", Some (changelog "0.1.0-rc.1" (updater "A.fsproj"))
        ],
        normal,
        None
        "release title outside release branch", code, pr "fix/thing" "someone" "chore: release A 1.0.0", Some "publish"
        "scoped release title outside release branch", code, pr "fix/thing" "someone" "chore(release): A 1.0.0", Some "publish"
    ]

let checks =
    stage "test release version ownership" {
        proc {
            let! ctx = Proc.context

            for name, edits, args, expected in cases do
                let dir =
                    Path.Combine (Path.GetTempPath (), "anime-version-" + Guid.NewGuid().ToString("N"))

                Directory.CreateDirectory dir |> ignore

                try
                    let git args =
                        Cmd.exec
                            "git"
                            ([
                                "-c"
                                "user.name=t"
                                "-c"
                                "user.email=t@example.com"
                                "-c"
                                "core.autocrlf=false"
                             ]
                             @ args)
                        |> Cmd.workdir dir
                        |> Proc.run

                    let commit =
                        proc {
                            do! git [ "add"; "-A" ]
                            do! git [ "commit"; "-qm"; "fixture"; "--allow-empty" ]
                        }

                    let write path (value: string option) =
                        let full = Path.Combine (dir, path)

                        Directory.CreateDirectory (Path.GetDirectoryName full)
                        |> ignore

                        match value with
                        | Some text -> File.WriteAllText (full, text)
                        | None -> File.Delete full

                    do! git [ "init"; "-q" ]
                    write projectPath (Some (project version))
                    write changePath (Some log)
                    do! commit

                    for path, value in edits do
                        write path value

                    if not edits.IsEmpty then
                        do! commit

                    let script = Path.Combine (ctx.WorkDir, ".github/scripts/check_versioning.py")
                    let python = if OperatingSystem.IsWindows () then "python" else "python3"

                    let! result =
                        Cmd.exec python ([ "-I"; script; "--root"; dir ] @ args)
                        |> Proc.attempt

                    match expected with
                    | None when result.ExitCode = 0 -> ()
                    | Some diagnostic when
                        result.ExitCode = 1
                        && result.Stderr.Contains (diagnostic: string)
                        ->
                        ()
                    | _ -> failwith (name + ": " + result.Stdout + result.Stderr)
                finally
                    for file in Directory.EnumerateFiles (dir, "*", SearchOption.AllDirectories) do
                        if File.GetAttributes(file).HasFlag FileAttributes.ReadOnly then
                            File.SetAttributes (file, FileAttributes.Normal)

                    Directory.Delete (dir, true)
        }
    }
