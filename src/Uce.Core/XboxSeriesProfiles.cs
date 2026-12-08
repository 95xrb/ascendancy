namespace Uce;

public static class XboxSeriesProfiles
{
    public const string X = "xbox-series-x";
    public const string S = "xbox-series-s";

    public static Engine SeriesX { get; } = new(X, "Xbox Series | X", "ACE", "Director GDK compatibil");
    public static Engine SeriesS { get; } = new(S, "Xbox Series | S", "ACE", "Director GDK compatibil");

    public static bool Contains(string? engine) => engine is X or S;

    public static string ConsoleName(string profile) => profile == S ? "series-s" : "series-x";

    public static string? Normalize(string? engine) => engine switch
    {
        "xbox-series-uce" => X,
        _ => engine
    };
}
