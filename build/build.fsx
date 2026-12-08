open System
open System.IO
open System.IO.Compression
open System.Diagnostics
open System.Text.Json
open System.Text.RegularExpressions

let home = Path.Combine(__SOURCE_DIRECTORY__, "..") |> Path.GetFullPath
let solution = Path.Combine(home, "Plainion.GraphViz.sln")
let viewer = "Plainion.GraphViz.Viewer"
let actorHost = "Plainion.GraphViz.Actors.Host"

let version =
    match fsi.CommandLineArgs |> Array.skip 1 with
    | [| version |] when Regex.IsMatch(version, @"\A[0-9]+\.[0-9]+(\.[0-9]+)?\z") -> version
    | _ -> failwith "Usage: dotnet fsi .\\build\\build.fsx -- <version> (for example, 8.8)"

let dotnet captureOutput args =
    let info = ProcessStartInfo("dotnet", WorkingDirectory = home, RedirectStandardOutput = captureOutput)
    args |> List.iter info.ArgumentList.Add
    use child = Process.Start(info)
    let output = if captureOutput then child.StandardOutput.ReadToEnd() else ""
    child.WaitForExit()
    if child.ExitCode <> 0 then
        failwithf "dotnet %s failed with exit code %d.\n%s" (String.concat " " args) child.ExitCode output
    output

let projects =
    (dotnet true [ "sln"; solution; "list" ]).Split('\n', StringSplitOptions.TrimEntries)
    |> Array.filter (fun path -> path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
    |> Array.map (fun path -> path, Path.GetFileNameWithoutExtension(path))

let modules =
    projects
    |> Array.filter (fun (_, name) ->
        name.StartsWith("Plainion.GraphViz.Modules.", StringComparison.OrdinalIgnoreCase)
        && not (name.EndsWith(".Tests", StringComparison.OrdinalIgnoreCase)))

if Array.isEmpty modules then
    failwith "No module projects found in the solution."

let apps =
    projects |> Array.filter (fun (_, name) -> name = viewer || name = actorHost)

let scratch = Directory.CreateTempSubdirectory("Plainion.GraphViz-package-")
try
    let payload = Path.Combine(scratch.FullName, "payload")
    let filterPath = Path.Combine(scratch.FullName, "Release.slnf")
    let filter =
        {| solution =
            {| path = Path.GetRelativePath(scratch.FullName, solution)
               projects = Array.append apps modules |> Array.map fst |} |}
    File.WriteAllText(filterPath, JsonSerializer.Serialize(filter))

    // The viewer discovers modules next to its executable. Keep the release projects in one output directory.
    dotnet false [ "build"; filterPath; "-c"; "Release"; $"-p:OutDir={payload}" ] |> ignore

    let requiredFiles =
        [ "dot.exe"
          $"{viewer}.xaml"
          for app in [ viewer; actorHost ] do
              for extension in [ ".exe"; ".dll"; ".deps.json"; ".runtimeconfig.json" ] do
                  app + extension
          for _, name in modules do
              name + ".dll" ]
    match requiredFiles |> List.filter (fun name -> not (File.Exists(Path.Combine(payload, name)))) with
    | [] -> ()
    | missing -> failwithf "Release output is missing: %s" (String.concat ", " missing)

    let archiveName = $"Plainion.GraphViz-{version}.zip"
    let archive = Path.Combine(scratch.FullName, archiveName)
    ZipFile.CreateFromDirectory(payload, archive)
    let bin = Directory.CreateDirectory(Path.Combine(home, "bin"))
    let destination = Path.Combine(bin.FullName, archiveName)
    File.Move(archive, destination, true)
    printfn "Created %s with %d module assemblies." destination modules.Length
finally
    scratch.Delete(true)
