# Outline Smooth Normals Generator — User Guide

<p align="center">
  🌍
  <a href="./README.md">中文</a> |
  English |
  <a href="./README_JA.md">日本語</a>
</p>

Computes **smooth normals** for a mesh and bakes them into the mesh, for backface-extrusion outlines that fix cracking at hard edges.

The tool itself is pure editor C# and is **render-pipeline agnostic**. The outline shaders ship per-pipeline as Samples (URP / Built-in) — import the one you need.

---

## Upgrading from 1.6.x and Earlier

**Projects that only use vertex color or tangent-channel storage are unaffected** and can skip this section — not a single byte changed in those two formats.

`1.7.0` changed the **UV channel** storage format from "three-component raw direction" to "two-component octahedral encoding". The new shaders cannot decode the old data, **and this is impossible to detect on the GPU side** — vertex assembly pads the missing component with 0, so two-component data and three-component data whose z happens to be exactly 0 are bit-for-bit identical inside the shader; every conceivable test has a real counterexample. There is no room for automatic compatibility here: the only way out is to re-bake.

The symptom is that **the outline directions are wrong across the whole model**, with no error reported.

### Which Case Applies to You

| Your usage | After upgrading the package | What you have to do |
| --- | --- | --- |
| **Using the Pass template**, or calling `OSN_GetSmoothNormalOS` / `OSN_DecodeTexCoord` | The decode logic is upgraded along with the package and **immediately starts reading old data as the new format** | Re-bake once |
| **Hand-written** `normalize(v.uv1.xyz)`, as in "Minimal form" | **Unaffected** — you never called this library's decoder | ⚠ See the separate note below |
| Custom storage via the `CustomStorageWriter` delegate | Unaffected; encoding and decoding are entirely in your own hands | Nothing |

> ⚠️ **Projects that hand-wrote `normalize(v.uv1.xyz)` are the easiest to trip up**: everything works right after the package upgrade, which makes it very tempting to assume you are not among the affected — but **it breaks the moment you re-bake**. Change that line to `OSN_OctDecode(v.uv1.xy)` before re-baking; the two have to happen together.

### Which Meshes Migrate Automatically

The `AssetPostprocessor` version number was bumped, so **meshes produced through the model importer with [Auto-Bake on Import](#auto-bake-on-import) enabled** are reimported and re-baked automatically after the upgrade.

**These two kinds are not**, and have to be re-baked by hand once:

- Meshes **baked manually** from the tool window;
- Meshes **duplicated to a standalone `.asset`** (they are not import outputs).

### How to Tell Which Meshes Are Still in the Old Format

Open the tool window, select the mesh, and look at "Data Channel Overview" in the right panel: a TEXCOORD channel with 3 components is flagged **`▲ Possibly an old format`**. Regenerate on that channel to migrate it — the material needs no change.

This is a **strong hint, not a verdict** — mesh merging unifies UV dimensions to the largest one, and other tools that write three-component directions into UVs (vegetation wind, VAT, etc.) match it just as well. Conversely, migrated two-component data is numerically indistinguishable from an ordinary texture UV, so it can only ever report "has data".

---

## Directory Structure

```
com.alefeng.outlinesmoothnormalsgenerator/
├── package.json
├── CHANGELOG.md
├── LICENSE.md
├── README.md                                        ← Chinese usage doc
├── Editor/
│   ├── OutlineSmoothNormalsGeneratorWindow.cs       ← Main window (with embedded live preview)
│   ├── OutlineSmoothNormalsCalculator.cs            ← Smooth-normal core (angle-weighted + tolerance merge)
│   ├── OutlineSmoothNormalsCodec.cs                 ← Storage-format codec (C# mirror of the .hlsl)
│   ├── StorageWriter.cs                             ← Writes vertex color / tangent / TEXCOORD
│   ├── OutlineBakeConfig.cs                         ← Storage settings (where and how to write)
│   ├── OutlineMeshSession.cs                        ← Unsaved / edited state and revert snapshots, survives recompiling
│   ├── OutlineEditFile.cs                           ← Edit files (.osnedits next to the model)
│   ├── OutlineEditSet.cs                            ← Extracts manual edits and applies them to an updated model
│   ├── OutlineNormalsImportProcessor.cs             ← Auto-bake on import (AssetPostprocessor + hooks)
│   ├── OutlineNormalsSettings.cs                    ← Auto-bake config (persisted to ProjectSettings/)
│   ├── OutlineMeshValidator.cs                      ← Mesh health check
│   ├── NormalEdit/                                  ← Normal editing (Scene view editing stage)
│   │   ├── OutlineNormalEditStage.cs                ← The stage: enter / apply / cancel
│   │   ├── OutlineNormalEditData.cs                 ← Undoable editing state
│   │   ├── OutlineNormalEditTool.cs                 ← Selection, rotation handle, shortcuts
│   │   ├── OutlineStrengthBrush.cs                  ← Brush for strength and depth offset
│   │   ├── OutlineStrengthTexture.cs                ← Converts strength to and from a mask texture, paints on textures
│   │   ├── OutlineMirror.cs                         ← Symmetry
│   │   ├── OutlineNormalOps.cs                      ← Direction, falloff and brush operations
│   │   ├── OutlineNormalEditView.cs                 ← Drawing of segments and points
│   │   └── OutlineNormalEditOverlay.cs              ← The editing panel in the Scene view
│   ├── OutlineShaderGUI.cs                          ← Custom material inspector for the outline shader
│   ├── Localization/                                ← UI strings (Chinese / English / Japanese)
│   │   ├── OutlineLocale.cs                         ← Language switching core (EditorPrefs + the switch widget)
│   │   ├── LocWindow.cs                             ← Tool window strings
│   │   ├── LocValidator.cs                          ← Mesh health check strings
│   │   ├── LocShaderGUI.cs                          ← Material inspector strings
│   │   ├── LocNormalEdit.cs                         ← Normal editing strings
│   │   ├── LocEditFile.cs                           ← Edit file and edit transfer strings
│   │   └── LocLog.cs                                ← Console log strings + the shared prefix
│   ├── UI/                                          ← Editor look & feel (palette / styles / draw primitives)
│   │   ├── OutlineEditorStyles.cs                   ← The single source for the palette and every GUIStyle
│   │   └── OutlineEditorGUI.cs                      ← Segmented buttons, action buttons, status rows, …
│   ├── Shader/OutlinePreview.shader                 ← Editor-preview only
│   └── OutlineSmoothNormalsGenerator.Editor.asmdef
├── Shader/                                          ← ★ Public interface, include it straight into your shader
│   ├── OutlineSmoothNormals.hlsl                    ← THE single source of truth: decode + space resolve + extrusion math
│   ├── OutlinePassCommon.hlsl                       ← Outline Pass template body (not included directly)
│   ├── OutlinePassURP.hlsl                          ← Outline Pass template · URP adapter
│   ├── OutlinePassBuiltIn.hlsl                      ← Outline Pass template · Built-in adapter
│   └── Demo/
│       └── OutlineNPR.hlsl                          ← Demo-only NPR lighting (cel shading + rim), not needed in production
└── Samples~/
    ├── URP/          → Sample "Outline Shader (URP) & Demo"
    └── BuiltIn/      → Sample "Outline Shader (Built-in RP) & Demo"
```

**The four files at the root of `Shader/` are the ones you use directly** — see [Using the Outline In-Game](#using-the-outline-in-game) for how to wire them up. Only the contents of the `Demo/` subfolder exist purely to make the demo scene look nicer; a production shader never has to touch them.

`OutlineSmoothNormals.hlsl` is shared by the editor preview, the Pass templates, and both demo outline shaders. There is exactly one copy of the decode math, so "preview looks right but the real render doesn't" is structurally impossible — and `#include`-ing it instead of copying it out serves the same purpose for your own shader: when the library is upgraded, your shader stays correct with it.

---

## Import an Outline Shader (Required)

> This document targets users who have **already installed the package**. For installation (UPM git URL / copying into `Packages/`), see the repository root README.

The core package **does not include** the outline shader — that would tie the package to a specific pipeline. In Package Manager, select this package → `Samples` → **import the one matching your pipeline**:

| Sample | Shader name |
|---|---|
| Outline Shader (URP) & Demo | `OutlineSmoothNormalsGenerator/Outline URP` |
| Outline Shader (Built-in RP) & Demo | `OutlineSmoothNormalsGenerator/Outline Built-in` |

They can coexist (different names), but a project has only one pipeline, so normally you only need the matching one.

![The Samples tab of this package in the Package Manager; click Import](./Docs~/Images/samples_import.png)

Each Sample comes with demo scenes:

| Scene | Contents |
| --- | --- |
| `OutlineDemo` | Original normals, smooth normals, and a normal visualization side by side |
| `OutlineStrengthDepthDemo` | [Outline strength](#outline-strength) and [outline depth offset](#outline-depth-offset) side by side. Each pair uses the same mesh; only the material settings differ |
| `UnityChan` (URP only) | The effect on a character |

![The OutlineStrengthDepthDemo scene: on the left two tufts of hair, the one using strength tapers to a point; on the right two heads, the one using depth offset has no inner line around the nose](./Docs~/Images/demo_strength_depth.png)

> The tool itself is in the core package; the menu **`Tools > Smooth Normal Generator`** is available right after the package is installed. Importing a Sample only gets you the outline shader — it has nothing to do with whether the tool menu appears.

---

## Quick Start

![Quick start: pick a target → generate → orbit the preview](./Docs~/Images/quickstart_EN.gif)

![The "Smooth Normal Generator" tab: control panel on the left, data channel status top-right, live outline preview bottom-right](./Docs~/Images/tool_generate_EN.png)

### 1. Open the Tool

`Tools > Smooth Normal Generator`

### 2. Pick a Target

Select a target and the tool reads it automatically. The target can be:

- A **scene object / model** (`.fbx` / `.obj`, etc.) **/ prefab** — each is **traversed across its whole hierarchy** (including children) to collect every mesh.
- A **Mesh asset** — a standalone `.asset` in the Project, or a Mesh sub-asset under an expanded FBX, used directly.

You can also drag any of the above into the "Target" field manually.

When there are multiple meshes, the target area shows a **scrollable checkbox list** ("Select All / Clear" on top, all selected by default when a new source loads, auto-deduplicated when one mesh is shared by several renderers). **Checking** decides which meshes Generate / Save / Save As act on, and which the preview shows; **clicking a mesh name** makes it the **focus** — the mesh info and channel status on the right reflect the focused mesh.

### 3. Make Sure the Mesh Is Writable

If the mesh comes from a `.fbx` or other model file, it is a **read-only imported sub-asset** — anything written to it is lost on the next reimport. The tool detects this and blocks a direct save. There are two ways to keep the result:

- **`Save to Edit File`** (recommended): creates an `.osnedits` file next to the model. From then on every import generates the smooth normals and puts your manual edits back. Scene references stay as they are, and nothing is lost when the model file is updated. See [Edit files](#edit-files).
- **`Duplicate to standalone Mesh…`**: makes a writable `.asset` that is no longer tied to the model.

> When a **scene object** is selected, the new `.asset` is reassigned onto the object automatically; when an **asset** (Mesh / model / prefab) is selected there is no component to write back to, so only a standalone `.asset` is created — reference it yourself. A standalone, writable `.asset` mesh is already writable — just save it in step 4, no duplication needed.

### 4. Choose a Storage Mode and Space, then Generate

Pick a [storage mode](#storage-mode) (which channel to write into) and a [storage space](#storage-space) (which space the direction itself is written in — **Tangent Space by default**, and mandatory for skinned meshes), click **`▶ Generate Smooth Normals`**, then **`Save`** to write to disk.

> Both have to be set to the **same values** on the material later, or the outline is wrong — with no error reported.

### 5. Preview

The right side of the window is the live preview (**embedded**, not a separate window), showing all **checked** meshes (multi-selected meshes are laid out at their relative positions in the hierarchy and the camera frames them all; a placeholder is shown when nothing is checked):

- Left-drag to orbit, scroll to zoom, middle-drag to pan
- Toggle **Show Smooth Normals** (green) and **Show Original Normals** (blue) to overlay and compare (focused mesh)
- Adjust outline width / color, model smoothness / metallic, background color

The preview shares the exact same decode and extrusion math as the real render — what you see is what you get.

---

## UI Reference

The tool window has two tabs at the top: **Smooth Normal Generator** (manual workflow) and **Auto-Bake On Import** (see [Auto-Bake on Import](#auto-bake-on-import)). This section walks top-to-bottom through every region of the "Smooth Normal Generator" tab — cross-reference the screenshot in [Quick Start](#quick-start) above: **the left column is the control panel; the right column shows data channel status on top and the live preview & parameters below.**

### UI Language

Below the header of each tab sits a **`中文` / `English` / `日本語`** switch. Click one and the
change is immediate — both columns, the help boxes, the dialogs, the Console log and the outline
material's Inspector all follow. **Chinese is the default.**

- The preference lives in **`EditorPrefs`** (key `OutlineSmoothNormals.Language`), stored
  **per machine**: it is never version-controlled, so switching language does not produce a diff
  for your teammates, and opening the package in another Unity project keeps your choice.
- Both tabs draw their own switch, but they set the same value — either one works.
- For precision, **English terms stay verbatim in all three languages**: identifiers such as
  `TEXCOORD1 (mesh.uv2)`, `SkinnedMeshRenderer`, `tangent.xyz` and `Read/Write` are never
  translated, and the Chinese and Japanese storage-mode buttons keep the English name alongside
  (e.g. `顶点色 / Vertex Color`, `頂点カラー / Vertex Color`).
- In the material inspector, **`Smooth Normal Source`, `Vertex Color Channel`,
  `Smooth Normal Space`, `Base Color Mode`, `Outline Strength Source`, `Outline Width Mask`,
  `Outline Depth Source` and `Outline Depth Offset` show their English names in all three
  languages** — all three documents point you to them by exactly those names, so translating
  them would only make them unfindable. Every other material property uses the English name
  declared in the shader, with a Japanese translation in Japanese.

> The menu path `Tools > Smooth Normal Generator` cannot be localized (Unity's `MenuItem`
> requires a constant string), so it stays English in all three languages.

### Left Panel · Target
- **Target**: the current source object / asset; the `×` on the right clears it. You can drag a scene object, Mesh, model, or prefab directly into this field.
- **Mesh list (N / M selected)**: every mesh discovered from the source. `Select All` / `Clear` on top toggle the checkboxes at once.
  - The **checkbox** decides which meshes are batch-processed — Generate / Save / Save As act on **all checked meshes**, and the preview shows all of them at once.
  - **Clicking a mesh name** makes it the **focus** (highlighted row): the "Mesh Info", "Data Channel Status", and the normal-visualization overlay in the preview all apply only to the focused mesh.
  - Each row is tagged with its renderer type (`MeshFilter` / `SkinnedMeshRenderer`); below the focused mesh, two more tags show its renderer and mesh name.
  - The info bar below states the current checked count and the "batch acts on all, status shows the focus only" rule.

### Left Panel · Mesh Info (collapsible)
Expand to see the focused mesh's **vertex count, triangle count, sub-mesh count**, plus whether it has **normals / tangents / vertex colors** and whether each **TEXCOORD0–7** channel holds data (with component count). Use it to quickly check whether the target channel is already occupied before writing.

### Left Panel · Storage Mode
Three tabs — **Vertex Color / Tangent Channel / UV Channel** — decide where the smooth normal is written (trade-offs in [Storage Mode](#storage-mode); the buttons also carry hover tooltips):
- **Vertex Color**: pick an `RG / GB / BA` channel pair; the "Vertex Color Channel Status" below marks, per channel, the components **about to be overwritten** (e.g. in BA mode B←octahedral X, A←octahedral Y), while unselected channels keep their original values; `Clear RG / GB / BA` wipes the data by channel pair.
- **Tangent Channel**: writes the direction straight into `tangent.xyz`; ⚠ this overwrites the original tangent — use "Recalculate Tangents" in the panel to restore real tangents when needed.
- **UV Channel**: choose `TEXCOORD0–7` from the dropdown (each can be cleared individually); choosing `TEXCOORD0` (the main texture UV) asks for confirmation.

### Left Panel · Storage Space
Two more tabs below the storage-mode panel — **Object Space / Tangent Space** — decide which space the direction itself is written in, which is **orthogonal** to which channel it is written into (the reasoning is in [Storage Space](#storage-space); the buttons carry detailed hover tooltips).

- **Tangent Space is the default**, because it is correct for both static and skinned meshes.
- The whole block greys out under **Tangent Channel** storage: there the tangent *is* the data, so there is no basis left to rebuild from — and none needed.
- ⚠ The material's **Smooth Normal Space** must match what you pick here, otherwise the whole outline is skewed and nothing is reported.

### Left Panel · Outline Strength Channel
Decides where each vertex's **outline strength** is stored (see [Outline Strength](#outline-strength) for how to choose). The first option depends on the storage mode: **Off** when the direction is stored in vertex color, **With Normal** otherwise. The other four are the vertex color channels `R / G / B / A`.

- Vertex color channels occupied by the smooth normal are greyed out.
- After enabling a vertex color channel for the first time, click Generate once to set it to full width.
- Existing strength is **kept** when you regenerate. If that location holds data of unknown origin, you are asked whether to keep or reset it.

### Left Panel · Outline Depth Offset Channel
Decides which vertex color channel holds each vertex's **depth offset** (see [Outline Depth Offset](#outline-depth-offset) for what it does). **Off** by default. Channels used by the smooth normal or the outline strength are greyed out. Everything else works like the Outline Strength Channel.

### Left Panel · Generate
- The **Merge Tolerance** slider (default `0.0001`; see [Merge Tolerance](#merge-tolerance)).
- The **▶ Generate Smooth Normals** button: its label shows the current storage channel and checked count live (e.g. "→ Vertex Color ×6"); clicking it computes and writes into `sharedMesh` for every checked mesh.
- **✎ Edit Normals in Scene View**: opens [Normal Editing](#normal-editing) for the focused mesh.
- **Edit source**: pick a mesh and click **Apply edits** to move its manual edits onto the focused mesh. See [Keeping Edits After a Model Update](#keeping-edits-after-a-model-update).
- If any checked mesh has **manually edited directions**, you are asked before generating whether to keep them, overwrite them, or cancel.
- If the focused mesh has data problems, a **health check** card appears at the top of this region (see [Mesh Health Check](#mesh-health-check)); on errors you're asked to confirm before generating.

### Left Panel Bottom · Save
The `↺ Revert this change`, `Save`, `Save to Edit File`, and `Duplicate to standalone Mesh…` buttons fixed at the bottom — see [Data Safety](#data-safety) for what they do and their caveats.

### Right Panel Top · Data Channel Overview
Three cards — Vertex Color / Tangent / TEXCOORD — mark each channel's status ("has data / empty", etc.; criteria and wording in [Data Status](#data-status)). Always reflects the **focused** mesh.

### Right Panel Bottom · Outline Preview & Parameters
The embedded live preview: **left-drag to orbit, scroll to zoom, middle-drag to pan**. The badge in the top-left (e.g. "● Vertex Color · Tangent Space") is a **read-only** indicator of which channel and which space the preview is decoding from, following the "Storage Mode" and "Storage Space" on the left. The preview shares one decode / extrusion math with the production shader — what you see is what you get. The parameter panel on the right, top to bottom:

| Group | Parameter | Description |
|---|---|---|
| **Outline** | Show Outline | Turn the outline Pass on / off. |
| | Outline Color | The outline's color. |
| | Outline Width | `0.001–0.1`, same scale as the shader's `_OutlineWidth` — directly comparable. |
| | Width Mode | **Screen space** (uniform width, distance-independent) / **World space** (offset in world units, shrinking with distance). |
| | Depth offset | Appears once a depth offset channel is selected. How far fully painted points are pushed back; corresponds to `_OutlineDepthOffset` on the material. |
| **Model** | Show Model | Turn the base model on / off (turn it off to see only the outline). |
| | Base Color / Smoothness / Metallic | Preview material look; Smoothness and Metallic range `0–1`. |
| **Viewport** | Background Color | Preview background color. |
| **Normal Visualization** | Show Smooth Normals | Overlay green smooth-normal line segments. |
| | Normal Length | Segment length, `0.005–0.5`. |
| | Smooth Normal Color | Color of the smooth-normal segments. |
| | Show Original Normals | Overlay blue original normals to compare direction differences at hard edges. |
| | Original Normal Color | Color of the original-normal segments. |
| | **Show in Scene View** | Draw both sets of normals into the Scene view as well; see the next section. |
| **Camera** | Yaw / Pitch / Distance | Set the view precisely (you can also drag / scroll in the viewport). |
| | Reset View | Reset the angles and auto-frame all checked meshes. |

![Width modes: screen space stays the same at any distance, world space shrinks with distance](./Docs~/Images/width_mode.gif)

![Smooth normals (green) and original normals (blue) together: a hard corner has three original normals but only one smooth normal](./Docs~/Images/normals_compare.png)

> The overlay segments in the embedded preview are drawn only for the **focused** mesh; the preview render shows **all checked** meshes (laid out at their relative positions in the hierarchy when multi-selected).

### Scene View Normal Overlay

The embedded preview renders the static mesh in its **bind pose**, where skinning differences are invisible — yet the entire point of [tangent-space storage](#storage-space) is "the outline doesn't tear apart under skinned animation". Tick **Show in Scene View** to verify it in the real scene:

- Applies to **all checked scene meshes** (a directly selected Mesh asset has no scene position, so it is skipped with a note).
- A `SkinnedMeshRenderer` is read in its **current pose** — while an **animation is playing**, the normals should stay glued to the surface throughout. If they fan out at a joint, the space the data was baked in doesn't match what the material is set to.
- Above a certain vertex count the display is decimated automatically, and the panel **states plainly** that it is "showing a 1/N sample".
- It is recomputed on every Scene repaint, so only turn it on while investigating. Closing the tool window stops the drawing automatically.

---

## Storage Mode

The smooth normal has to be written into some block of the mesh's vertex data. All three modes store a **full 3D direction**; they only differ in "which data they occupy, how precise they are, and what they clash with" — choosing one basically comes down to "which data block of this mesh is free?".

| Storage mode | Precision | Footprint | Main clash |
| --- | --- | --- | --- |
| **Vertex Color** | ~1° (octahedral encoding, 8-bit × 2) | Cheapest, 2 byte channels | Overwrites the selected channel pair; collides when the model's vertex colors are already used for something else (AO / masks / wind) |
| **Tangent Channel** | 3 full floats | The entire `tangent` | ⚠ Overwrites the original tangent → **normal maps break** |
| **UV Channel** | ~5e-6° (octahedral encoding, float × 2) | One UV channel (2 floats / vertex) | Fewest; ⚠ but `TEXCOORD0` is the main texture UV, and writing there destroys the texture mapping |

Vertex color's 1° error is far below anything outline extrusion can reveal, so **the default is fine**. Stay off the tangent channel if you need normal maps; move to `TEXCOORD1` or later if vertex color is already taken.

> The octahedral encoding is a full-sphere bijection with no hemisphere compression, so there is no sign ambiguity — vertices that coincide at a hard-edge corner with differing normals still decode to one and the same direction. That is exactly why the early "store XY + rebuild Z + take the sign from the normal" scheme cracked the outline open at the very corners it was meant to fix.

> **As of `1.7.0` the UV channel stores a two-component octahedral encoding** (it used to be the raw three-component direction). Two `float32`s give an octahedral round-trip angular error of about `5e-6°` — the same floating-point rounding-noise tier as the `5e-7°` of storing `xyz` directly — in exchange for 4 bytes saved per vertex. **UV data baked with `1.6.x` or earlier cannot be decoded under `1.7.0`**; see [Upgrading from 1.6.x and Earlier](#upgrading-from-16x-and-earlier).

> ⚠️ The precisions in the table are the **in-editor** values. Unity's `Project Settings → Player → Vertex Compression` by default compresses the tangent and every TEXCOORD except the lightmap UV down to `fp16` **at build time**, at which point the real error of the tangent channel and the UV channel is about `6e-3°` (still far better than vertex color's 1°, so it doesn't change the trade-off). Vertex color is 8-bit to begin with and is unaffected.

---

## Storage Space

The other dimension, **orthogonal** to which channel you write into: which space the direction itself is written in.

| Storage space | What is stored | Works for |
| --- | --- | --- |
| **Object Space** | The object-space direction in bind pose, used as-is after decoding | Static meshes only |
| **Tangent Space** | Coordinates relative to each vertex's own TBN, rebuilt at decode time from the **post-skinning** normal and tangent | Both static and skinned meshes (**default**) |

### Why skinned meshes need tangent space

When a `SkinnedMeshRenderer` skins a mesh, Unity transforms **POSITION / NORMAL / TANGENT**, but **COLOR and TEXCOORD are passed through untouched — they are not skinned**.

So an object-space direction stored in vertex color / TEXCOORD ends up with "the vertices following the bones while the extrusion direction stays in bind pose": the outline tears apart as soon as a joint bends.

![Skinning compared: in object space (left) the outline disappears on the bent part; in tangent space (right) it stays complete](./Docs~/Images/skinned_space.gif)

Tangent-space coordinates, on the other hand, are a **skinning invariant**: with `S = a·T + b·B + c·N`, skinning applies approximately a rotation `R` to that vertex, and since `N` and `T` are both transformed along with it, `a·T' + b·B' + c·N' = R·S` — exactly the direction it should be after skinning, while `(a, b, c)` never changes. This is the same reason normal maps work on skeletal animation.

### Usage notes

- **The mesh must have valid tangents**: `Tangents` in the model import settings must not be `None`. But this does **not** occupy the tangent, so normal maps still work — the tangent is a *basis* here, not a storage location.
- **Not applicable to tangent-channel storage**: that would overwrite the very tangent the basis rebuild depends on. It is not needed either — Unity skins `tangent.xyz` as a direction, so an object-space direction stored there follows the animation naturally. The tool greys "Storage Space" out automatically in that mode.
- ⚠ **The material must be set to match.** Both spaces store nothing but a unit direction, indistinguishable from the data alone; picking the wrong one raises no error, the outline is simply skewed as a whole.
- ⚠ **Reimporting the model can desynchronize it**: the bake uses the normals / tangents as they were at that moment, so re-importing later with a different tangent-generation method silently invalidates the baked data. **Tangent space is therefore best paired with [Auto-Bake on Import](#auto-bake-on-import)** — the bake happens inside the import pipeline, after tangent generation, so the two always come from the same source.
- Precision is unaffected: what is encoded is still a unit direction, still ~1° in vertex color.

> Where UVs degenerate (three collinear or coincident UVs) the tangent is a zero vector or collinear with the normal and cannot form an orthogonal basis. Such vertices are reported as a ratio by the [Mesh Health Check](#mesh-health-check), and the outline there degrades to extruding along the original vertex normal.

---

## Outline Strength

Besides the direction, every vertex can store an **outline strength** from `0` to `1` that controls the local outline width: `1` is the width set on the material, `0` means no outline at all.

![Painting the outline of one ear down to 0 in the Scene view, then restoring it](./Docs~/Images/edit_strength.gif)

### Where it is stored

| Source | Location | Use it when | Cost |
| --- | --- | --- | --- |
| **With Normal** | Tangent storage: `tangent.w`; UV storage: the `z` of the same channel | The direction is stored in the tangent or a UV | UV storage takes 4 more bytes per vertex; not available when the direction is in vertex color |
| **Vertex Color** | Any one of `R / G / B / A` | The most common choice; can also be painted in a DCC tool and imported with the FBX | One 8-bit vertex color channel |
| **Width mask texture** | The R channel of a grayscale texture, sampled with `TEXCOORD0` | The mesh has no free channel, or you want to paint in an image editor | One texture sample in the vertex stage; places with overlapping texture UV can only hold one value |

All three can be painted with the brush in [Normal Editing](#normal-editing); textures can be [painted directly on the model](#painting-on-a-mask-texture) too. The width is read **per vertex**, so detail depends on vertex density — a texture does not make it finer.

### Material settings

**Outline Strength Source** on the material must match the choice in the tool:

| Outline Strength Channel in the tool | Outline Strength Source on the material |
| --- | --- |
| Off / With Normal | `With Normal` |
| `R` / `G` / `B` / `A` | `Vertex Color R` / `G` / `B` / `A` |
| — (using a mask texture) | `Width Mask`, plus an **Outline Width Mask** texture (turn sRGB off in its import settings) |

> Data without painted strength is always full width, so existing data and materials look the same after upgrading and need no re-bake.

> ⚠️ If a mesh has **Mesh Compression** enabled, strength stored in `tangent.w` is lost on save (it returns to full width). Use a vertex color channel instead, or turn compression off for that mesh.

---

## Outline Depth Offset

**Inner lines** around the nose, folds, or hair strands can be distracting. Painting the outline strength down to `0` removes the silhouette along with them. Depth offset instead pushes the outline **away from the camera**, so it hides behind the model's own surface: inner lines disappear while the silhouette stays intact.

![Left: default. Right: depth offset on the whole body — inner lines disappear, the silhouette is unchanged](./Docs~/Images/depth_compare.png)

Every vertex stores an amount from `0` to `1`. Multiplied by the **maximum distance** on the material, it gives how far the outline is pushed back. Only the depth changes, not the width or the position of the outline.

How to use it:

1. Pick a free vertex color channel under [Outline Depth Offset Channel](#left-panel--outline-depth-offset-channel) in the tool window, and click Generate once.
2. Enter [Normal Editing](#normal-editing), switch to Depth Offset, and paint where inner lines should go.
3. On the material, set **Outline Depth Source** to the same channel and **Outline Depth Offset** to a suitable distance (world units, `0.1` by default).

> Use a distance that just hides the inner lines. If it is too large, parts in front of the body such as arms lose their outline too.

> Vertex color stores `1 − offset`, so white means no offset. Meshes that were never painted and existing materials are not affected.

---

## Normal Editing

When the calculated result is not what you want, edit the **direction**, the **outline strength**, and the **depth offset** of the smooth normals directly in the Scene view.

![Selecting corners of a cube and rotating their normals; the outline follows](./Docs~/Images/edit_direction.gif)

### Entering and leaving

1. In the tool window, click the mesh you want to edit to make it the **focus**.
2. Click **`✎ Edit Normals in Scene View`** below Generate. The Scene view switches to an isolated editing stage (similar to Prefab Mode) that shows only this model.
3. When done, click **`Apply`** in the panel to write back to the mesh, or **`Exit`**, where you can discard the changes.
4. Click **`Save`** in the tool window to write to disk (use **`Save to Edit File`** for meshes inside a model file).

- You edit a temporary copy: the mesh is untouched until you apply, and the scene is never marked dirty.
- Scene objects, models, prefabs, and Mesh assets can all be edited, always in the bind pose.
- Children with mirrored or non-uniform scale are shown in the mesh's own coordinates, so they may face a different way than in the scene. The result is not affected.
- If the current storage channel holds no usable smooth normals, editing starts from the calculated result, and the panel says so.
- `Ctrl+Z` / `Ctrl+Y` work normally inside the stage.
- Play mode is blocked while editing, and changed scripts recompile only after you leave.

### The editing panel

![The three modes of the editing panel: Direction, Strength, and Depth Offset](./Docs~/Images/edit_panel_EN.png)

### Direction

Vertices at the same position are always selected and edited as **one point**, so editing never cracks the outline.

| Action | How |
| --- | --- |
| Select | Click or drag a box; `Shift` adds, `Ctrl` removes; `Ctrl+A` all, `Ctrl+I` invert, `Esc` clear, `L` select linked |
| Rotate | Drag the rotation handle; hold `Ctrl` to snap; the handle follows Global / Local in the toolbar |
| Set a direction | Type XYZ in the panel (object space) |
| Average | Give all selected points the same averaged direction |
| Smooth | Move towards neighboring points; click repeatedly for more |
| Flip / Reset | Reverse the direction / go back to the calculated smooth normal |
| Copy / Paste | `Ctrl+C` / `Ctrl+V` |
| Target point | Shows a draggable target; make normals spread **away from** it (good for hair and rounded parts) or **point at** it |
| Frame | `F` frames the selected points |

Only visible points can be selected by default; turn on **X-Ray** to reach hidden ones.

### Symmetry and falloff

![Selecting one point on a sphere and rotating it: nearby points follow with distance, and the other side gets the mirrored change](./Docs~/Images/edit_symmetry.gif)

| Option | What it does |
| --- | --- |
| **Symmetry** | Editing one side applies the mirrored change to the other side, in all three modes. Pick the axis `X` / `Y` / `Z` first; the mirror plane is placed at the origin or the model center automatically. Affected points are shown in blue |
| `+X → −X` / `−X → +X` | Mirrors a whole side onto the other. Only the data of the current mode is copied |
| **Falloff** | Points around the selection follow along, fading out with distance; `[` / `]` changes the range. Distance is measured over the surface, so upper and lower lips or neighboring fingers do not affect each other |

If the two sides of the model are not fully symmetric, the panel shows how many points have a counterpart. The rest are not mirrored.

### Outline strength

Choose an [Outline Strength Channel](#left-panel--outline-strength-channel) in the tool window before you start editing, then switch the panel to Strength. The model shows a heat map: blue = `0`, red = `1`.

| Action | How |
| --- | --- |
| Paint | Drag with the left button to move towards the **target value**; a target of `0` erases the outline |
| Smooth | Hold `Shift` while painting |
| Restore full width | Hold `Ctrl` while painting |
| Brush size | `[` / `]`, or the slider in the panel |
| Fill | Set the selected points (select them in Direction) or the whole mesh to the target value |

### Painting on a mask texture

If the mesh has no free channel, or you already use a width mask texture, switch **Paint to** at the top of the Strength panel to **Mask texture**:

1. Assign a texture, or click **`New texture`**.
2. Paint as usual.
3. Click **`Apply`** to write what you painted straight into that texture.

- Only the painted part of the R channel changes. Other pixels and the G / B / A channels stay as they are, so the mask can share a texture with other masks.
- Strength stored on the mesh is not modified, and no strength channel is needed. On the material, set **Outline Strength Source** to `Width Mask` and assign the same texture.
- You can undo as usual before applying. Apply writes the file right away, and Revert cannot undo it.
- The mesh needs texture UV (`TEXCOORD0`), and only 8-bit PNG files are supported.
- When both sides share the same texture UV, turn on [Symmetry](#symmetry-and-falloff) before painting; otherwise the other side changes too. The texture is read back after applying, and you are told if it differs.

### Converting to and from a mask texture

With **Paint to** set to **Mesh**, the bottom of the Strength panel lets you:

- **Export mask**: save the painted strength as a grayscale texture laid out by the texture UV (`TEXCOORD0`). To use it, set **Outline Strength Source** on the material to `Width Mask` and assign the texture.
- **Import**: replace the current strength with the contents of a texture. You can keep painting afterwards.

The export is read back and checked. If it reports a difference, the texture UV usually overlaps (for example both sides share one half), or the resolution is too low.

### Depth offset

Choose an [Outline Depth Offset Channel](#left-panel--outline-depth-offset-channel) before you start editing. It works like strength, except that a target value of `1` pushes the outline back all the way so inner lines disappear, and painting with `Ctrl` removes the offset. **Max distance** only affects the preview here; keep it equal to the material.

![Painting the hair: inner lines on both sides disappear while the silhouette stays](./Docs~/Images/edit_depth.gif)

### Notes

- **Regenerating asks what to do with manually edited directions**: keep them (only the other points are recalculated) or overwrite everything. Painted strength and depth offset are always kept. The "edited by hand" mark is stored with the mesh asset as a label in its `.meta` (`OSN-Edited-*`), so you are still asked after restarting Unity.
- Meshes inside model files (`.fbx` etc.) cannot be saved directly. Use **`Save to Edit File`** or **`Duplicate to standalone Mesh…`**.

---

## Keeping Edits After a Model Update

### Edit files

After editing a mesh inside an `.fbx` or other model, click **`Save to Edit File`**. This creates `<model>.fbx.osnedits` next to the model. From then on, every import generates the smooth normals with the settings in that file and puts back the edited directions, strength, and depth offset.

- **The model file is not modified**, and there is no need to duplicate the mesh or replace scene references. Delete the edit file to go back to the original.
- Commit it together with the model. It takes effect for everyone who pulls it.
- Moving or renaming the model inside Unity moves the edit file along with it.
- It works whether or not [Auto-Bake on Import](#auto-bake-on-import) is enabled. If both apply to the same mesh, the edit file wins.
- The vertex color channels used for strength and depth offset also come from the edit file and replace the same channels in the model.
- When you select the model again, the tool picks up the storage settings used at that time.

After a model update, edits are matched like this:

| What changed in the model | How edits are matched |
| --- | --- |
| Vertices moved or proportions changed, topology unchanged | Vertex by vertex; everything is kept |
| Vertices or faces were added or removed | By the nearest position. Points further away than 1% of the model size are not applied, and the Console lists how many |
| The mesh was renamed | No match; the Console tells you. Change the name back to fix it |

When the surface is deformed, the edited directions turn together with it.

> When a model contains meshes with the same name, they are told apart by their path in the model hierarchy. If you move one of them in the hierarchy, its edits no longer match and the Console tells you. Such edit files need version `1.11.0` or later.

### Applying edits from another mesh

If you already have a standalone Mesh and want to switch to the updated model:

1. Select the mesh in the new model and make it the focus. Use the same storage settings as before.
2. In the Generate section, pick the old standalone Mesh as **Edit source** and click **Apply edits**.
3. Save.

Meshes edited with `1.9.0` can be used as the source too.

---

## Auto-Bake on Import

![The "Auto-Bake On Import" tab: enable switch, match rules, storage mode, and merge tolerance; config stored under ProjectSettings/](./Docs~/Images/tool_auto_EN.png)

Beyond the manual workflow above, the tool can **bake automatically on import**: as soon as a model that matches the rule is (re)imported, smooth normals are written into the mesh — no need to run the tool manually, no need to duplicate a standalone Mesh.

**Non-destructive**: the write happens during import, on the mesh being imported, and persists with the import output; make it stop matching, or turn the switch off, then reimport — and the original mesh is back.

### Enable & Configure

Open the **"Auto-Bake On Import" tab** at the top of the tool window:

| Setting | Description |
|---|---|
| **Enable auto-bake on import** | Master switch, off by default. |
| **Match rules** | Two conditions that can be ticked independently; see the next section. |
| **Storage mode** | Vertex color / tangent channel / `TEXCOORD0`–`7`, same meaning as the manual workflow; the shader must read the same channel. See [Storage Mode](#storage-mode). |
| **Storage space** | Object Space / Tangent Space, Tangent Space by default; the shader must use the same space. See [Storage Space](#storage-space). Not applicable under tangent-channel storage — greyed out automatically. |
| **Merge tolerance** | Same as the "Merge Tolerance" section below. |

The config persists to `ProjectSettings/OutlineSmoothNormals.asset`, versioned with the project so the whole team shares one setting.

> After changing the config, already-imported models are not re-baked automatically — just reimport them (right-click `Reimport`) once.

### Match Rules

Each of the two conditions can be ticked on its own, and **when both are ticked they are intersected** (a model is baked only when it satisfies both):

| Condition | Description |
|---|---|
| **By filename suffix** | The filename (without extension) ends with the given suffix, case-insensitive. On by default, with `_Outline` as the default suffix, e.g. `Hero_Outline.fbx`. |
| **By folder path** | The asset lives under the given folder **and its subfolders**. Just drag a folder into the object slot. |

Example: with both ticked, suffix `_Outline` and folder `Assets/Characters`, only models like `Assets/Characters/**/Hero_Outline.fbx` are baked.

- The folder is matched as a **path prefix, up to the directory separator**, so sibling directories such as `Assets/Characters2/` or `Assets/Old/Characters_backup/` are **not** matched by accident.
- Either condition **counts as no match when left empty** (an empty suffix, or no folder specified); **with neither condition ticked, nothing matches either**. An empty config is never interpreted as "match everything" — otherwise every model in the project would already have been rewritten the moment you hadn't finished filling in the settings.
- **Renaming a model to add the suffix** or **dragging it into the target folder** does not trigger a Unity reimport on its own; the tool detects such moves and issues the missing reimport for you.

### Extension Hooks (advanced)

For private pipelines that the built-in "match rules + three storage modes" can't cover, two static delegates let you take over, falling back to the defaults when unset. Typically assign them once on load with `[InitializeOnLoadMethod]`:

```csharp
using UnityEditor;
using OutlineSmoothNormalsGenerator;

static class MyOutlineAutoBake
{
    [InitializeOnLoadMethod]
    static void Register()
    {
        // Custom match rule: decide by label / import settings, replacing the built-in suffix and folder conditions
        OutlineNormalsImportProcessor.ShouldBakeRule = (assetPath, importer) =>
            assetPath.StartsWith("Assets/Characters/");

        // Custom storage: receive the mesh and the object-space smooth normals, encode / write them yourself
        OutlineNormalsImportProcessor.CustomStorageWriter = (mesh, smoothNormals) =>
        {
            // …your own write logic; the shader reads it back in the matching format…
        };
    }
}
```

### Mesh Health Check

Before generating / baking, the tool scans the mesh data and reports anything it can't process or that would affect the result (missing normals, zero / NaN normals, degenerate triangles, too many coincident vertices at one position, Read/Write disabled, etc.). In the manual workflow the report shows as a card at the top of the "Generate" region (with a confirm before generating on errors); during auto-bake it is written to the Console and meshes with errors are skipped.

---

### About TEXCOORD Naming

There are 8 channels (`TEXCOORD0`–`TEXCOORD7`), always referred to as **`TEXCOORDn`**, in **identity correspondence** with the `mesh.SetUVs(n)` index.

Avoiding the "UV1 / UV2" naming is deliberate: Unity's own `mesh.uv2` is actually `TEXCOORD1`, so the name and index are naturally off by one — very easy to get wrong.

> ⚠️ **`TEXCOORD0` is the model's main texture UV** (`mesh.uv`). Writing to it destroys the texture mapping and affects every object referencing that sharedMesh. The default is `TEXCOORD1`; only pick `TEXCOORD0` when that channel is genuinely free (e.g. a procedural mesh), and the tool asks for confirmation.

---

## Merge Tolerance

Vertices at the "same position" are merged and averaged. But seam vertices typically differ by ~1e-6 after DCC export, FBX float truncation, or scaling — with exact equality they wouldn't merge, and the tool would silently fail at exactly the seams where it matters most. Hence the **merge tolerance** (default `0.0001`).

> **Known limitation**: internally the position is quantized to an integer grid by the tolerance. Two points that happen to straddle a grid boundary are still split apart. Fully correct behavior would need neighbor-cell probing or union-find. Rounding is the standard approach, at the cost that **the tolerance must be far smaller than the model's smallest real feature size** — too large a tolerance wrongly merges vertices that should stay separate and deforms the outline.

---

## Data Status

The "Data Channel Overview" on the right shows each channel's status:

- `● Likely smooth normals` — a strong heuristic matched
- `▲ Possibly an old format` — TEXCOORD only: 3 components of near-unit length, likely data baked with `1.6.x` or earlier; needs a re-bake (data with [outline strength](#outline-strength) also has 3 components, but is not marked as old)
- `○ Has data` — has data, but can't tell whether it's smooth normals
- `✕ Empty` — the channel has no data

> Why it caps at "**likely**": whether a channel actually holds smooth normals **cannot be determined from the data** — once encoded it's just ordinary numbers, indistinguishable from any vertex color / texture UV. Claiming certainty would be lying.
>
> Since `1.7.0` the TEXCOORD situation has changed: this tool writes 2 components, and texture UVs are usually 2 components as well, so **data in the new format can only be reported as "has data"**. The very signal that used to identify smooth normals (3 components + near-unit length) has instead become the hint "this is an old format" — but that is likewise only a strong hint: mesh merging unifies UV dimensions to the largest one, and other tools that write three-component directions into UVs match it too. Vertex color reports "has / no data" as it always has.

---

## Data Safety

| Button | Effect |
|---|---|
| `Save` | Writes the changes of **all checked** meshes back to their `.asset`. When a mesh isn't writable it **blocks** and explains why — never a fake success. |
| `Save to Edit File` | For meshes inside model files: saves to the `.osnedits` file next to the model, which is applied again on every import. See [Edit files](#edit-files). |
| `Duplicate to standalone Mesh…` | Copies **all checked** meshes into writable `.asset`s (a name dialog when one is checked; a folder picker + batch when several are), auto-reassigning onto scene objects. |
| `↺ Revert this change` | Roll back to the state before this generate / clear. |

> **This tool does not rely on Unity's Undo.** `Undo.RecordObject` does not reliably track mesh vertex data, and is entirely ineffective for immutable imported sub-assets. "Revert this change" is the tool's own session snapshot — treat it as authoritative. It survives script recompiles, and is discarded when you switch targets or restart Unity.
>
> The [Normal Editing](#normal-editing) stage is the exception: it undoes its own editing data, so `Ctrl+Z` is safe to use there.

Clearing is inside each storage mode's panel (vertex color clears by channel pair; tangent restores real tangents via "Recalculate Tangents"; TEXCOORD clears per channel).

---

## Using the Outline In-Game

### Method 1: Use the Sample shader directly

1. Create a new material for the model and set its shader to `OutlineSmoothNormalsGenerator/Outline URP` (or `... /Outline Built-in`).
2. In **Smooth Normal Source**, pick the **same** storage channel you used when generating (vertex color / tangent channel / `TEXCOORD0`–`TEXCOORD7`). For vertex color mode, also set **Vertex Color Channel** to the same pair used when baking.
3. Set **Smooth Normal Space** to the same [storage space](#storage-space) you generated with (`Tangent Space` by default). ⚠ Getting this one wrong **raises no error** — the outline is simply skewed as a whole, so check it first when the outline looks off.
4. If you painted [outline strength](#outline-strength), set **Outline Strength Source** to the matching source.
5. If you painted [depth offset](#outline-depth-offset), set **Outline Depth Source** to the matching channel.
6. Adjust outline color and width. **Width Mode** can be **screen space** (uniform width, distance-independent) or **world space** (offset in world units, shrinking with distance).

![The material inspector: these settings must match the ones used when generating](./Docs~/Images/material_inspector_EN.png)

The `VertexNormal` mode extrudes along the raw vertex normals — the "without this tool" look, handy for a direct comparison.

The shader has two passes: `OUTLINE` (front-face-culled extruded outline) + `FORWARD` (basic NPR: two-step cel shading + rim, tunable in the material inspector). The material's **Base Color Mode** also offers a set of **debug options** that show the smooth-normal data directly as color (vertex color / tangent / `UV0`–`UV7`, unlit) for eyeballing the generated result; switch back to **Base Map** for production.

### Method 2: Wire the Pass template into your own shader (recommended)

Real projects usually have their own main material. The package ships a ready-made `OUTLINE` Pass template: **wiring it up takes two steps and you never copy any decode code**; when the library is upgraded later, your shader is updated along with it — no manual patching.

Both demo outline shaders take exactly this path — if the template breaks, the demos expose it immediately.

#### Step 1: Add the 6 outline properties

ShaderLab has no macros, so this `Properties` block has to be copied:

```shaderlab
[Header(Outline)]
_OutlineColor   ("Outline Color", Color) = (0,0,0,1)
[PowerSlider(3.0)]
_OutlineWidth   ("Outline Width", Range(0, 0.1)) = 0.015
[Enum(Screen Space, 0, World Space, 1)]
_OutlineWidthMode ("Outline Width Mode", Float) = 0
_SmoothNormalSrc ("Smooth Normal Source", Float) = 0
[Enum(RG, 0, GB, 1, BA, 2)]
_VCChannel      ("Vertex Color Channel", Float) = 2
[Enum(Object Space, 0, Tangent Space, 1)]
_SmoothNormalSpace ("Smooth Normal Space", Float) = 1
```

`_SmoothNormalSrc` has 11 options, past the `[KeywordEnum]` limit, which is why it carries no `[Enum]`. To get a dropdown, point the `CustomEditor` at the end of your shader to this package's custom inspector:

```shaderlab
CustomEditor "OutlineSmoothNormalsGenerator.OutlineShaderGUI"
```

#### Step 2: Add one Pass

**URP** — copy the whole block:

```shaderlab
Pass
{
    Name "OUTLINE"
    Tags { "LightMode" = "SRPDefaultUnlit" }

    Cull Front          // Draw back faces only; the exposed rim is the outline
    ZWrite On
    ZTest LEqual

    HLSLPROGRAM
    #pragma vertex   OSN_OutlineVert
    #pragma fragment OSN_OutlineFrag

    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.alefeng.outlinesmoothnormalsgenerator/Shader/OutlineSmoothNormals.hlsl"

    CBUFFER_START(UnityPerMaterial)
        // ↓↓ Your own material properties; must be identical to the CBUFFER in every other Pass
        float4 _BaseColor;
        float4 _BaseMap_ST;
        // ↑↑
        OSN_OUTLINE_MATERIAL_FIELDS
    CBUFFER_END

    #include "Packages/com.alefeng.outlinesmoothnormalsgenerator/Shader/OutlinePassURP.hlsl"
    ENDHLSL
}
```

**Built-in** — copy the whole block:

```shaderlab
Pass
{
    Name "OUTLINE"
    Tags { "LightMode" = "Always" }

    Cull Front
    ZWrite On
    ZTest LEqual

    CGPROGRAM
    #pragma vertex   OSN_OutlineVert
    #pragma fragment OSN_OutlineFrag

    #include "UnityCG.cginc"
    #include "Packages/com.alefeng.outlinesmoothnormalsgenerator/Shader/OutlineSmoothNormals.hlsl"

    // Built-in has no SRP Batcher — declare them as plain uniforms, no CBUFFER needed.
    OSN_OUTLINE_MATERIAL_FIELDS

    #include "Packages/com.alefeng.outlinesmoothnormalsgenerator/Shader/OutlinePassBuiltIn.hlsl"
    ENDCG
}
```

#### Step 3 (optional): Enable outline strength and depth offset

[Outline strength](#outline-strength) is **off by default** in custom shaders, and the outline is always full width. To enable it, add two things.

A macro **before** `include OutlineSmoothNormals.hlsl`. In URP, add it to **every pass** that uses `OSN_OUTLINE_MATERIAL_FIELDS`, otherwise the CBUFFERs of the passes no longer match; in Built-in, only the outline pass needs it:

```hlsl
#define OSN_OUTLINE_STRENGTH
#include "Packages/com.alefeng.outlinesmoothnormalsgenerator/Shader/OutlineSmoothNormals.hlsl"
```

And two more properties in the `Properties` block:

```shaderlab
[Enum(With Normal, 0, Vertex Color R, 1, Vertex Color G, 2, Vertex Color B, 3, Vertex Color A, 4, Width Mask, 5)]
_OutlineStrengthSrc ("Outline Strength Source", Float) = 0
[NoScaleOffset]
_OutlineWidthMask ("Outline Width Mask", 2D) = "white" {}
```

If you wrote your own frag, call `OSN_ClipZeroStrength(IN.strength)` at the top; otherwise single-sided surfaces with strength `0` still show the outline color from behind.

[Outline depth offset](#outline-depth-offset) is off by default as well and is enabled the same way. You can use either one on its own:

```hlsl
#define OSN_OUTLINE_DEPTH_OFFSET   // goes in the same places as OSN_OUTLINE_STRENGTH
```

```shaderlab
[Enum(Off, 0, Vertex Color R, 1, Vertex Color G, 2, Vertex Color B, 3, Vertex Color A, 4)]
_OutlineDepthSrc ("Outline Depth Source", Float) = 0
_OutlineDepthOffset ("Outline Depth Offset", Range(0, 1)) = 0.1
```

#### Four things you must watch out for

- **The include order is fixed.** `OutlineSmoothNormals.hlsl` must come **before** the property declarations (they use macros defined in it), and the Pass template **after** them (its vertex shader uses those uniforms). Get the order wrong and it simply fails to compile.

- **SRP Batcher (URP only): `UnityPerMaterial` must be byte-for-byte identical across all Passes.** One missing entry or a different order makes the batcher **silently fall back** — no error, just lost performance, the hardest kind of bug to track down. That is why the outline properties go into that **one single** CBUFFER via `OSN_OUTLINE_MATERIAL_FIELDS`, and why **every one of your Passes must carry the macro** in the same position.

- **The outline Pass must come before your base rendering Pass.** It runs `Cull Front + ZWrite On`, writing back-face depth first so the front faces can cover the inside properly.

- **`LightMode`**: URP uses `SRPDefaultUnlit`, which gets the outline Pass rendered automatically with no Renderer Feature; Built-in uses `Always`, meaning the Pass is lighting-independent and rendered once per object (`ForwardBase` would drag it into per-light rendering and draw it repeatedly).

Only want to change how the outline color is computed (e.g. tint it from a texture)? Don't edit the template — write your own frag, point `#pragma fragment` at it, and keep using `OSN_OutlineVert`.

---

## Reading the Smooth Normal in a Shader

The Pass template above is enough for most cases. This section is for people who **need full control over the vertex shader** — say the outline has to stack with vertex animation, or the project is vertex-bandwidth sensitive and doesn't want to declare the 8 TEXCOORDs the template does.

**Either way, `#include` the shared library** rather than hand-rolling the decode — that was exactly the source of a string of early "preview doesn't match the real render" defects in this plugin.

### General form (storage mode switchable on the material at runtime)

```hlsl
#include "Packages/com.alefeng.outlinesmoothnormalsgenerator/Shader/OutlineSmoothNormals.hlsl"

// ① Get the smooth normal: decode + space resolve in one call
float3 smoothNormalOS = OSN_GetSmoothNormalOS(
    _SmoothNormalSrc, _SmoothNormalSpace, v.color, v.tangent,
    v.uv0.xyz, v.uv1.xyz, v.uv2.xyz, v.uv3.xyz,
    v.uv4.xyz, v.uv5.xyz, v.uv6.xyz, v.uv7.xyz,
    v.normal, _VCChannel);

// ② Extrude (URP; for Built-in swap the two Transforms for
//    UnityObjectToWorldNormal / UnityObjectToClipPos)
float3 normalWS = TransformObjectToWorldNormal(smoothNormalOS);
float4 clipPos  = TransformObjectToHClip(v.positionOS.xyz);
o.positionCS    = OSN_ApplyOutlineOffset(clipPos, normalWS, _OutlineWidth, _OutlineWidthMode);
```

Internally `OSN_GetSmoothNormalOS` is two steps: "decode → resolve by storage space". Those two **must always come as a pair**, and skipping the second one raises no error at all — the outline is simply skewed as a whole — which is why they were merged into one function. If you really do need them separately, they are `OSN_SelectSmoothNormalOS` and `OSN_ResolveSmoothNormalSpace`.

`OSN_ApplyOutlineOffset` handles three things that are easy to get wrong: transforming the normal with the inverse-transpose matrix (otherwise the outline skews under non-uniform scale), taking the offset direction in **clip space** (otherwise it's affected by FOV / aspect ratio), and guarding against a zero-length direction (otherwise a normal facing straight at the camera makes `normalize` produce NaN and the GPU drops the whole triangle). The last argument is the width mode: `0` screen space (uniform width), `1` world space (shrinking with distance).

To support [outline strength](#outline-strength), fetch one more factor and multiply it into the width (the last argument is the sampled mask value; pass `1` if you do not use a mask):

```hlsl
float strength = OSN_GetOutlineStrength(
    _OutlineStrengthSrc, _SmoothNormalSrc, v.color, v.tangent,
    v.uv0.xyz, v.uv1.xyz, v.uv2.xyz, v.uv3.xyz,
    v.uv4.xyz, v.uv5.xyz, v.uv6.xyz, v.uv7.xyz,
    1.0);

o.positionCS = OSN_ApplyOutlineOffset(clipPos, normalWS, _OutlineWidth * strength, _OutlineWidthMode);
```

For [outline depth offset](#outline-depth-offset), add `#define OSN_OUTLINE_DEPTH_OFFSET` before the include and push the result back after extruding:

```hlsl
float push = OSN_GetOutlineDepthOffset(_OutlineDepthSrc, v.color) * _OutlineDepthOffset;
o.positionCS = OSN_ApplyOutlineDepthOffset(o.positionCS, push);
```

### Minimal form (storage mode hard-coded in the shader)

Production projects usually settle on one storage mode project-wide. There is then no need to keep the runtime switch on the material, and therefore no need to declare 8 TEXCOORDs — just call the matching decoder, with zero branching:

```hlsl
// e.g. the whole project uses "vertex color BA + tangent space"
// The vertex input only needs POSITION / NORMAL / TANGENT / COLOR — not a single UV
float3 smoothNormalOS = OSN_OctDecode(v.color.ba);                       // decode vertex color BA
smoothNormalOS = OSN_TangentToObject(smoothNormalOS, v.normal, v.tangent); // tangent space → object space
```

Object-space storage drops the second line. For TEXCOORD storage replace the first line with `OSN_OctDecode(v.uv1.xy)` (that channel stores a two-component octahedral encoding — the same encoding as vertex color, only far more precise); for tangent-channel storage replace it with `normalize(v.tangent.xyz)` (that mode is always object space, so the second line isn't needed either).

> ⚠️ **Note for projects upgrading from `1.6.x` and earlier**: this line used to be `normalize(v.uv1.xyz)`. Because you never call this library's decoder, upgrading the package **will not** break it right away — but **it breaks the moment you re-bake**. Changing it to `OSN_OctDecode(v.uv1.xy)` and re-baking are two things that must be done together; see [Upgrading from 1.6.x and Earlier](#upgrading-from-16x-and-earlier).

If you need outline strength, multiply the width by the stored value directly: the channel itself for vertex color (e.g. `v.color.r`), `saturate(abs(v.tangent.w))` for tangent storage, or `saturate(1.0 - v.uv1.z)` for TEXCOORD storage.

`Smooth Normal Source` / `Smooth Normal Space` in the material inspector are dead weight at that point and the two properties can be left undeclared — but **do write a comment in the shader stating which combination you hard-coded**, or there will be no trail to follow when the storage mode changes later.

### If You'd Rather Not include at All

Only tangent-channel mode, **under object-space storage**, can be normalized straight into a direction:

```hlsl
float3 smoothNormalOS = normalize(v.tangent.xyz);
```

Vertex color and TEXCOORD are both octahedral-encoded and need decoding — they share the exact same function, differing only in where the values are read from and how precise they are (vertex color is 8-bit × 2, TEXCOORD is float × 2):

```hlsl
float3 OctDecode(float2 f)
{
    f = f * 2.0 - 1.0;
    float3 n = float3(f.x, f.y, 1.0 - abs(f.x) - abs(f.y));
    float  t = saturate(-n.z);
    n.xy += (n.xy >= 0.0) ? -t : t;
    return normalize(n);
}

float3 smoothNormalOS = OctDecode(v.color.ba);  // vertex color BA channel pair
float3 smoothNormalOS = OctDecode(v.uv1.xy);    // or TEXCOORD1
```

⚠ If you baked with the default **tangent space**, you still have to rebuild the TBN and resolve it yourself — which is exactly what `OSN_TangentToObject` does, and hand-rolling it easily goes wrong on Gram-Schmidt re-orthogonalization and the `tangent.w` handedness.

**This route is not recommended**, and there are already two cautionary precedents: code copied out doesn't follow library upgrades — when `1.5.0` added storage spaces, every hand-copied shader had to be patched by hand, and missing it raises no error, the outline just quietly goes crooked; when `1.7.0` changed the TEXCOORD encoding format, every project that hand-wrote `normalize(v.uv1.xyz)` likewise had to switch over to the form above by hand.

---

## Caveats

- Smooth-normal computation is based on **vertex position merging**, tolerance default `0.0001` (see "Merge Tolerance" above).
- Modifying `sharedMesh` affects **every** object using that mesh. To affect a single object only, duplicate it first with "Duplicate to standalone Mesh".
- **When regenerating, you can keep or overwrite manually edited normal directions**; painted outline strength and depth offset are always kept.
- If a mesh has Mesh Compression enabled, outline strength stored in `tangent.w` is lost on save; see [Outline Strength](#outline-strength).
- **Tangent-channel mode overwrites the mesh's original tangents**, so shaders sampling a normal map get a wrong TBN.
- `Editor/Shader/OutlinePreview.shader` is for editor preview only — don't use it in production. If it's missing (usually an incomplete package install), the preview degrades to flat color with no outline offset.
- What is stored is always a **full 3D direction**, with no hemisphere compression; whether it lives in object space or tangent space is decided by [Storage Space](#storage-space).
- **As of `1.7.0` the TEXCOORD channel stores a two-component octahedral encoding**, indistinguishable from a texture UV in both dimension and value range, so the channel status can only report "has data"; conversely, "3 components" has become the hint for identifying old data — which is likewise only a strong hint, not a verdict (see [Data Status](#data-status)).
- ⚠ **Upgrading from `1.6.x` and earlier**: the data format of UV storage has changed and a re-bake is mandatory — the full migration steps are in [Upgrading from 1.6.x and Earlier](#upgrading-from-16x-and-earlier). Projects using only vertex color or the tangent channel are unaffected.
- ⚠ **Upgrading from `1.4.x`**: as of `1.5.0` the storage space defaults to tangent space, and the material's **Smooth Normal Space** defaults to `Tangent Space` accordingly — while all older data was baked in object space. Either **re-bake once**, or set that material property back to `Object Space`. Models going through [Auto-Bake on Import](#auto-bake-on-import) are re-baked automatically, no action needed.
- Meshes baked with an internal version prior to `1.0.0` must be **re-baked**.

---

## License

MIT License — free for commercial and non-commercial use.
