---
name: blender
description: Drive the running Blender (official Blender MCP add-on, localhost:9876) with Python to inspect, recolor, fix or export models for Unity. Use when the user says to use Blender, or a model needs a mesh, material, pivot or scale fix.
---

# blender

[`run_in_blender.py`](run_in_blender.py) runs a Python file inside the open Blender and prints the JSON reply:

```
python .claude/skills/blender/run_in_blender.py <file.py> [timeout_s]
```

The file sets a dict named `result`; exceptions come back as a traceback and exit code 1. Write
these files in the session scratchpad. UnityMCP's `blender_bridge` speaks another add-on's
protocol and times out here.

When the connection is refused, ask the user to open Blender and start the add-on's server.

## Steps

1. **Inspect.** Read `bpy.data.filepath`, `bpy.data.is_dirty`, and each object's name, type,
   dimensions, scale and materials. Done when you can name every object the job touches.
2. **Back up.** Code runs unsandboxed on the user's open file. Before the first edit, write a copy:
   `bpy.ops.wm.save_as_mainfile(filepath=<scratchpad>/backup.blend, copy=True)`.
   Opening another file, or saving over the user's, needs their yes. Done when the copy exists on disk.
3. **Edit** through `bpy.data` rather than `bpy.ops` where both work: operators depend on the
   active object and mode. Keep the job re-runnable: the same script twice gives the same result.
4. **Look.** Render the viewport to a PNG in the scratchpad and Read it:
   `bpy.context.scene.render.filepath = ...; bpy.ops.render.opengl(write_still=True, view_context=False)`
   (camera view; put the previous path back after).
5. **Export** with the settings below. Done when re-importing the FBX into an empty scene in a
   background Blender, or into Unity, gives the expected dimensions.

## Unity export

- 1 unit = 1 m; pivot at the base centre; rotation and scale applied; modifiers applied.
- Export only the selected objects:

```python
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={'MESH', 'EMPTY'},
    apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
    bake_space_transform=True, use_mesh_modifiers=True, path_mode='COPY', embed_textures=False)
```

- `bake_space_transform` is experimental in Blender: with parented objects, armatures or
  animation, check orientation on an asymmetric mesh and set it to `False` if it comes out turned.
- Export to the scratchpad first. Overwriting an FBX already in `Assets/` keeps its `.meta` (and
  so its GUID); keep object and material names, or scene references and material remaps break.
- The Quest pays for every triangle, material and draw call: merge what shares a material, and
  report the triangle and material counts before and after.
- A repeatable asset fix is checked into `Unity/Tools/`. Importing or placing the result in
  Unity follows the Editor pen (`CLAUDE.md`).
