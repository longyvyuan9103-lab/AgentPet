namespace SessionPaws.Skins;

public sealed record ImageSkinManifest(
    string Id,
    string DisplayName,
    string License,
    string Source,
    IReadOnlyDictionary<string, string> Images);
