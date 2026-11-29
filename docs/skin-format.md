# Skin format

This document describes the loader that exists in the current alpha. User-facing
skin import is not implemented, and ZIP packages are not currently supported.
The earlier ZIP/spritesheet format remains a future design and must not be
presented as an available feature.

The current optional development loader reads fixed directories under
`skins/Optional`. The bundled runtime mappings are:

```text
skins/Optional/deepseek-whale/
skins/Optional/claude-warm/
```

Each directory must contain:

```text
skin.json
LICENSE.txt
```

`skin.json` is a declarative manifest:

```json
{
  "id": "deepseek-whale",
  "displayName": "DeepSeek Whale",
  "license": "MIT",
  "source": "https://example.invalid/source",
  "images": {
    "default": "default.png",
    "thinking": "thinking.png",
    "done": "done.png",
    "error": "error.png"
  }
}
```

Required image states are `default`, `done`, and `error`. Optional image states
fall back to `default`. Images must be relative PNG paths that remain inside the
skin directory. Manifests, licenses, and images are declarative data; scripts,
executables, HTML, and automatic downloads are never loaded.

Current validation rejects missing required states, rooted or parent-traversing
paths, non-PNG images, missing files, and malformed JSON. Resource-size,
pixel-dimension, and reparse-point hardening remains required before enabling
user-installed skins.

## Licensing

Every optional skin must include a redistribution-compatible `LICENSE.txt`,
author attribution, source URL, and modification notes. Internet availability
alone is not permission to redistribute. Community skins remain excluded from
official Release output while provenance review is open.
