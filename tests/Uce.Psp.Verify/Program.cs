using Uce;

if (args.Length != 3)
{
    Console.Error.WriteLine("Arguments: PSP component directory, PSP homebrew EBOOT.PBP, test save directory");
    return 2;
}

// Use the same loader and callbacks as the desktop. Audio is counted in memory.
for (int boot = 1; boot <= 2; boot++)
{
    using var core = new PspSession(args[1], args[0], args[2]);
    var deadline = Environment.TickCount64 + 15000;
    long audioSamples = 0;
    var nonBlank = false;
    var frames = 0;
    var visibleFrames = 0;
    while (Environment.TickCount64 < deadline && !core.StopRequested && visibleFrames < 90)
    {
        core.RunFrame(visibleFrames is >= 30 and < 42 ? (ushort)1 : (ushort)0);
        audioSamples += core.Audio.Length;
        Thread.Sleep(3);
        if (core.RenderedFrames <= frames)
        {
            Thread.Sleep(5);
            continue;
        }
        frames = (int)core.RenderedFrames;
        if (!nonBlank)
        {
            var rgb = core.Rgb;
            for (var i = 3; i < rgb.Length; i += 3)
            {
                if (rgb[i] != rgb[0] || rgb[i + 1] != rgb[1] || rgb[i + 2] != rgb[2])
                {
                    nonBlank = true;
                    break;
                }
            }
        }
        if (nonBlank)
            visibleFrames++;
    }
    if (visibleFrames < 60 || audioSamples == 0 || core.Width != 480 || core.Height != 272)
        throw new InvalidOperationException($"PSP boot {boot}: frames={frames}, varied={nonBlank}, audio={audioSamples}, " +
            $"size={core.Width}x{core.Height}, shutdown={core.StopRequested}, message={core.CoreMessage}");
    Console.WriteLine($"PSP boot {boot}: {visibleFrames} display frames at {core.Width}x{core.Height}, {audioSamples} audio samples, host process {Environment.ProcessId}");
}
return 0;
