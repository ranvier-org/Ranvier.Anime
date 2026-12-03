open System
open System.Diagnostics
open System.IO

let build (args: string list) =
    let windows = OperatingSystem.IsWindows()
    let start = ProcessStartInfo(if windows then "python" else "python3")
    start.UseShellExecute <- false
    start.ArgumentList.Add "-I"
    start.ArgumentList.Add(Path.GetFullPath "Build/bootstrap.py")
    start.ArgumentList.Add "native"
    for arg in args do start.ArgumentList.Add arg
    use child = Process.Start start
    child.WaitForExit()
    child.ExitCode
