# Skin format

Skins are declarative ZIP packages. Executables, scripts, HTML, and automatic
downloads are not permitted.

## Required files

```text
manifest.json
license.json
spritesheet.png
preview.png
```

## Required states

- `idle`
- `thinking`
- `working`
- `waiting`
- `done`
- `error`
- `limit`

Each state identifies a sprite-sheet row, frame count, and frames per second.
All seven Phase 0 states are required.

Validation limits must include:

- frame count from 1 to 64;
- FPS from 1 to 60;
- non-negative row numbers within the sprite sheet;
- bounded image and extracted-package sizes;
- ZIP path traversal rejection.

## Licensing

Every distributed skin must include a redistribution-compatible license,
author attribution, source URL, and modification notes. Internet availability
alone is not permission to redistribute.
