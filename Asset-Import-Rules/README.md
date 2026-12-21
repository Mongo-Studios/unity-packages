# Asset Import Rules

Applies [ASSET_RULES.md](https://github.com/Mongo-Studios/studio-docs/blob/main/docs/ASSET_RULES.md) the first time a file is imported: mono on sound effects and voice, and the right texture type and sRGB from the name. Warns in the Console when a name breaks the rules.

## Install

Needs Unity 6000.0 or newer. Package Manager → **+** → **Install package from git URL**:

```
https://github.com/Mongo-Studios/unity-packages.git?path=/Asset-Import-Rules
```

## Use

Runs by itself when you add audio or textures under `Assets/`. It never renames files, and it never touches files that already have a `.meta`, so settings changed by hand are kept. Folders named `Plugins` or `ThirdParty` are ignored.
