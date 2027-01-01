# Dev Overlay

Runtime overlay that shows values pushed from any system and runs commands. Each category gets its own panel, which you can place where you want it. The overlay creates itself, so nothing goes in the scene.

## Install

Needs Unity 6000.7 or newer and the Input System. Package Manager → **+** → **Install package from git URL**:

```
https://github.com/Mongo-Studios/unity-packages.git?path=/Dev-Overlay
```

It exists in the Editor, and in builds with `DEV_BUILD` or `LOCAL_DEVELOPMENT_BUILD` in the build profile's scripting defines. In other builds the calls are left out by the compiler. The UI files are in a `Resources` folder, so they are included in every build.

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

Give a command a category to get a button for it in that panel. This is only for commands without arguments, where the usage is just the name:

```csharp
DevOverlay.AddCommand("refuel", "refuel", _ => Refuel(), "Power");
```

Add a dropdown when there is a list to choose from, such as the places you can jump to. It runs as soon as you click a choice, and gets the index of it:

```csharp
DevOverlay.AddDropdown("Progress", "Jump to", new[] { "Start", "Message from the boss", "The plant" }, index => Load((ECheckpoint)index));
```

It goes back to "Select…" each time, so the same choice can be clicked again. Adding one with the same name in the same category replaces the old one, so it is safe to call every time a scene loads.

**Tab** also fills in arguments. A list in the usage works by itself:

```csharp
DevOverlay.AddCommand("phase", "phase <buildup|peak|relax>", SetPhase);
```

For a list that changes, pass `options`. It gets the arguments before the one being typed, and returns the choices or `null`. Choices with spaces are left out, since arguments are split at spaces:

```csharp
DevOverlay.AddCommand("tp", "tp <room> [number]", Teleport,
    options: args => args.Length == 0 ? GetRoomNames() : null);
```

Skip gameplay input while `DevOverlay.IsTyping` is true. It is true while the command field is open and while the overlay has the mouse.

## Keys

- **F3**: show or hide. Pinned panels stay.
- **F4**: free the mouse for the overlay, and lock it again. **Escape** also locks it.
- **Enter**: open the command field, or run the command. **Escape** closes it.
- **Up / Down**: earlier commands. **Tab**: fill in the suggested command or argument, and again for the next one.
- **Page Up / Page Down**: scroll the command output.
- `help` lists the commands, `clear` empties the output, and `layout reset` puts the panels back.

## Panels

With the mouse free:

- Drag a panel by its header to the left, right or bottom of the screen. Drop it above, below or beside another panel.
- Click the header to collapse it.
- Click the pin to keep it on screen when the overlay is hidden.
- Click the cross to hide it. Hidden panels are listed next to the command field, where a click brings them back.

The layout is saved on your machine, in `PlayerPrefs`. A category that is removed and comes back returns to its place.

Colors and sizes are variables at the top of `Runtime/Resources/DevOverlay/DevOverlay.uss`.
