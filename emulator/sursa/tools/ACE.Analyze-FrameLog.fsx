open System
open System.Globalization
open System.IO
open System.Text.RegularExpressions

type FrameWindow =
    { Fps: float
      FrameMs: float
      Draws: float }

let parseNumber (value: string) = Double.Parse(value, CultureInfo.InvariantCulture)
let ansi = Regex("\\x1B\\[[0-?]*[ -/]*[@-~]")
let frameLine = Regex(@"(?:larp|victory)_gpu::host:\s+(?<fps>\d+(?:\.\d+)?) fps, (?<ms>\d+(?:\.\d+)?) ms/frame\b.*? (?<draws>\d+(?:\.\d+)?) draws/frame\b")

let tryFrame (line: string) =
    if not (line.Contains(" fps, ", StringComparison.Ordinal)) then None
    else
        let frame = frameLine.Match(ansi.Replace(line, ""))
        if not frame.Success then None
        else
            Some
                { Fps = parseNumber frame.Groups["fps"].Value
                  FrameMs = parseNumber frame.Groups["ms"].Value
                  Draws = parseNumber frame.Groups["draws"].Value }

let readWindows path =
    let file = if Directory.Exists path then Path.Combine(path, "renderer.log") else path
    File.ReadLines file |> Seq.choose tryFrame |> Seq.toArray

let percentile fraction (values: float array) =
    let sorted = Array.sort values
    let position = fraction * float (sorted.Length - 1)
    let lower = int (floor position)
    let upper = int (ceil position)
    sorted[lower] + (sorted[upper] - sorted[lower]) * (position - float lower)

let report minDraws path =
    let windows = readWindows path
    let gameplay = windows |> Array.filter (fun sample -> sample.Draws >= float minDraws)
    printfn "\n%s" (Path.GetFullPath path)
    printfn "Eșantioane incluse: %d din %d (minimum %d operații de desenare pe cadru)" gameplay.Length windows.Length minDraws
    if Array.isEmpty gameplay then
        printfn "Jurnalul nu are eșantioane care ating pragul ales."
        None
    else
        let fps = gameplay |> Array.map _.Fps
        let frameTimes = gameplay |> Array.map _.FrameMs
        let median = percentile 0.5 fps
        printfn "FPS randați, mediană %.1f | P10 %.1f | P90 %.1f" median (percentile 0.1 fps) (percentile 0.9 fps)
        printfn "Timp mediu pe cadru în ferestrele din jurnal, mediană %.1f ms | P95 %.1f ms"
            (percentile 0.5 frameTimes) (percentile 0.95 frameTimes)
        Some median

let usage () =
    printfn "dotnet fsi tools/Analyze-FrameLog.fsx [--min-draws N] <renderer.log sau dosar de sesiune> [al doilea jurnal]"
    printfn "Pragul implicit este 1000. Statisticile descriu ferestrele de măsurare din jurnal."

let run args =
    let minDraws, files =
        match args with
        | "--min-draws" :: value :: paths ->
            match Int32.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture) with
            | true, minimum when minimum >= 0 -> minimum, paths
            | _ -> invalidArg "--min-draws" "Pragul trebuie să fie un număr întreg pozitiv sau zero."
        | paths -> 1000, paths
    match files with
    | [ "--help" ] | [ "-h" ] -> usage (); 0
    | [ first ] -> if report minDraws first |> Option.isSome then 0 else 1
    | [ first; second ] ->
        let baseline = report minDraws first
        let candidate = report minDraws second
        match baseline, candidate with
        | Some before, Some after when before > 0.0 ->
            let change = (after / before - 1.0) * 100.0
            printfn "\nDiferența medianei: %.1f FPS (%s%%)" (after - before) (change.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture))
            0
        | _ -> 1
    | _ -> usage (); 2

try
    exit (run (fsi.CommandLineArgs |> Array.skip 1 |> Array.toList))
with
| :? IOException as error -> eprintfn "%s" error.Message; exit 2
| :? UnauthorizedAccessException as error -> eprintfn "%s" error.Message; exit 2
| :? ArgumentException as error -> eprintfn "%s" error.Message; exit 2
