# Settings

SessionPaws stores user preferences locally and applies them without restarting.

## Appearance

- Character size: 180 to 320 pixels.
- The app defaults to the project's original vector mascot.
- Optional community skins can be disabled without affecting the application.
- When enabled, DeepSeek and Claude sessions use the separately licensed
  artist-style packs under `skins/Optional`.
- Debug builds copy optional skins for local testing. Release builds exclude
  them by default; set `IncludeCommunitySkins=true` only after the asset
  licensing gate is closed.

## Speech

Available tone presets:

- concise;
- gentle;
- playful;
- professional;
- dry.

The user can also set:

- a nickname used at the beginning of the bubble;
- a custom suffix appended to every status phrase;
- custom status lines, one `state=text` entry per line;
- whether model, session, and Token rows appear.

Custom status keys are:

```text
idle
thinking
working
waiting
done
error
limit
```

Example:

```text
thinking=让我摸摸鱼鳍想一想
working=开始翻代码啦
done=搞定，收工！
```

Custom lines override the selected tone preset. The nickname and custom suffix
still apply around the chosen line.

## Interaction

- Single click opens or closes the speech bubble.
- Drag moves the pet.
- Right-click opens the context menu.
- The tray menu exposes show, refresh, settings, and exit.

Settings are saved atomically to `%LOCALAPPDATA%\SessionPaws\settings.json`.
Unknown or invalid values are normalized to safe defaults.

When that file does not exist, SessionPaws reads the historical
`%LOCALAPPDATA%\AgentPet\settings.json` and attempts to copy the normalized
settings to the new location. The old file is retained; a current SessionPaws
settings file always takes precedence.
