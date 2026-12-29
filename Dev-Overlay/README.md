# Dev Overlay

Runtime overlay that shows values pushed from any system and runs commands. It creates itself, so nothing goes in the scene.

## Install

Needs Unity 6000.7 or newer and the Input System. Package Manager → **+** → **Install package from git URL**:

```
https://github.com/Mongo-Studios/unity-packages.git?path=/Dev-Overlay
```

It exists in the Editor, and in builds with `DEV_BUILD` or `LOCAL_DEVELOPMENT_BUILD` in the build profile's scripting defines. In other builds the calls are left out by the compiler.

If your scripts use their own assembly definition, add a reference to `DevOverlay`.

## Use

```csharp
using Systems.Dev;

DevOverlay.Set("Power", "Fuel", fuel);
DevOverlay.Remove("Power");

DevOverlay.AddCommand("fuel", "fuel <amount>", args => {
    fuel = float.Parse(args[0]);
    return $"Fuel is {fuel}.";
});
DevOverlay.RemoveCommand("fuel");
```

Skip gameplay input while `DevOverlay.IsTyping` is true.

- **F3**: show or hide.
- **Enter**: open the command field, or run the command. **Escape** closes it.
- **Up / Down**: earlier commands. **Tab**: complete the name.
- **Page Up / Page Down**: scroll the values.
- `help` lists the commands, and `clear` empties the output.
