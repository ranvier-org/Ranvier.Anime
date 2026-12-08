/// <summary>The Navigator site of the Rocq Anime proofs. Run through <c>./build.sh proofs site</c>, which compiles the proofs and captures their facts first.</summary>
module Ranvier.Anime.Proofs.Site

open System
open Nacara.Core
open Nacara.Plugins

/// <summary>The site's path on its host, ending in a slash. <c>PROOFS_BASE_URL</c> overrides the root path.</summary>
let private baseUrl =
    match Environment.GetEnvironmentVariable "PROOFS_BASE_URL" with
    | null
    | "" -> "/"
    | value -> value

[<EntryPoint>]
let main args =
    let options =
        Rocq.defaults
        |> Rocq.project "../_CoqProject"
        |> Rocq.facts (Some ".work/facts.json")
        |> Rocq.config (Some "navigator.json")
        |> Rocq.home (Some ("Ranvier.Anime repository", "https://github.com/ranvier-org/Ranvier.Anime.NET"))

    let site =
        Site.create "Ranvier.Anime proofs"
        |> Site.baseUrl baseUrl
        |> Site.output "output"
        |> Site.noStaticFiles
        |> Rocq.register options
        |> LinkValidator.register
        |> Site.collection (
            Rocq.collection "proofs" options
            |> Collection.layout (Rocq.reader options)
        )

    Nacara.run site args
