namespace SessionPaws.Skins;

public sealed record SkinStateDefinition(
    int Row,
    int Frames,
    int Fps);

public sealed record SkinManifest(
    string Id,
    string Name,
    string Version,
    string Author,
    string License,
    IReadOnlyDictionary<string, SkinStateDefinition> States);