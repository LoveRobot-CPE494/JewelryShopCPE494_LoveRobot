# Unity know-how (`Unity/JewelryShop/`)

Language page: [C# / Unity standards](../../../Docs/standards/csharp-unity.md).

Adapted from the `unity-coder` skill of `where-it-went`.

- **Tests:** read `Docs/unity/TESTING.md` before your first run; every run is **scoped** to the
  fixtures that cover the change (its § Scope), never the whole suite. Two suites: EditMode
  (`JewelryShop.Tests`) and PlayMode (`JewelryShop.PlayModeTests`) under
  `Assets/Scripts/JewelryShop/Tests/`. Pure logic (order building, coordinate mapping, pricing,
  protocol messages) lives in `JewelryShop.Core` (`noEngineReferences`), the cheapest place to test.
- **Editor open → `unity-mcp`.** Batchmode fails while the Editor holds the project. Run tests and
  read the Console through `unity-mcp` (`Unity_RunCommand`, `Unity_GetConsoleLogs`) as
  `Docs/unity/TESTING.md` §B shows. If `unity-mcp` is not connected either, report **tests NOT run: Editor open, human must
  run them**.
- **`unity-mcp` does not lift the editor pen.** Use it to read state, compile, and run tests; do
  not create, move, or wire scene/prefab objects with it. (MCP wiring and layout,
  ADR-0014, belong to the main session only, never to a Role sub-agent.)
- **Compile errors first.** When the build is red, fix with the smallest diff that turns it green
  (an import, a type, a missing reference) before any refactor. Compile errors hide test results.
- **Input:** every key, mouse input and Controller button goes only in the Shortcut Config
  (`Assets/Input/Shortcuts.inputactions`, ADR-0028); never hard-code one in a script. A guard test
  fails on direct reads. After a binding change, regenerate `Docs/unity/SHORTCUTS.md` (cheat sheet).
- **Talking to the PC:** all messages to `Dobot/` go through one networking class with a typed
  message per command (order, tele-op pose, suction on/off, stop). A lost connection stops
  tele-op motion and shows it to the user.
- Visual and spatial checks (does the gem look right, is the POS terminal reachable) are human
  tasks: say what to look at.
