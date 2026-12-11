# AnimUV+ user guide

## Opening the AnimUV+ panel

To open the panel, the user selects a prop or building in the Asset Editor and clicks the **AnimUV+** toolbar button. Users can reposition the panel by dragging its title bar.

![AnimUV+ toolbar button](docs/assets/img/animuv_toolbar_button.png)

The panel identifies which kind of asset the user has selected and displays the relevant tools dynamically. Submeshes can be selected for animation as well using the **Building Mesh Selector** which is only available when a **Building** type asset has been selected. Mesh 0 is normally the base mesh in the array, and submeshes start at mesh ID 1. 

![AnimUV+ editor panel](docs/assets/img/animuv_full.png)

## Animation modes

### Single animation

**Single** plays one sequence on the selected mesh. The user sets **Columns** and **Rows** to match the sprite sheet grid. **Total frames** tells the animation where to stop before looping. **Cycles/min** sets how many times the sequence repeats each minute.

For a two-second clip at 30 frames per second (FPS), the user arranges the 60 frames on an 8 × 8 sheet. The settings are **8** for **Columns**, **8** for **Rows**, **60** for **Total frames**, and **30** for **Cycles/min**. Once the user clicks **Apply Shader Properties**, the animation loops once every two seconds and skips the last four cells. Those cells can remain empty or hold static artwork.

### Multi-animation 

![AnimUV+ Multi mode and frame range controls](docs/assets/img/animuv_multimenu.png)

**Multi** allows different parts of one mesh to play separate loops. One sprite sheet can hold up to four animation ranges. **Columns**, **Rows**, **Total frames**, and **Cycles/min** work the same way as in **Single**.

Under **Select Animation Range**, the user selects a button from **1** through **4** and enters its **Start** and **End** frames. Frame numbering begins at zero and includes both endpoints. On a 16-frame sheet, the ranges **0–7** and **8–15** each play an eight-frame loop. All ranges share the same **Cycles/min**. [Vertex painting](#vertex-painting) describes how users assign each loop to part of the mesh.

### Scrolling animation

![AnimUV+ Scroll mode and region controls](docs/assets/img/animuv_scrollmenu.png)

**Scrolling Animation** mode is for simple single frame, single direction scrolling animations and is a legacy mode included from Cities Skylines 1 that allows for large per-frame resolution up to 4k. The user selects **X** or **Y** for the axis and **Normal** or **Reverse** for the direction. **Cycles/min** sets the scroll speed. Setting both **Width** and **Height** to **0** scrolls the full texture. For a smaller region, the user enters both dimensions in pixels. The region starts at the texture’s top-left corner and must fit within the texture. The user clicks **Apply Shader Properties** to apply the scroll settings.

### Shader mode

The **Shader Mode** setting is available in all three animation modes. There are two different variants available that control alpha transparency rendering methods.

- **Default** works for solid surfaces and sharp cutout edges, such as lettering on a sign. Each pixel is either visible or transparent. Clean and most friendly for performance.
- **Transparent** supports partially see-through effects, such as glass or a fading hologram or light effect. Overlapping transparent surfaces can appear in the wrong order, so users should check the result from several angles.

## Creating spritesheets for AnimUV+ textures

### What is a Spritesheet?
A sprite sheet stores an image sequence in a grid, with one frame per cell. It uses traditional 2D animation to create animated textures or moving pictures. In regards to AnimUV+, a spritesheet can have both active animated frames, and clamped, static frames as demonstrated in this example sprite sheet below:

![Example animation sprite sheet](docs/assets/img/example_sprite_sheet.png)

### Preparing the animation source

Users can start with a video clip or an image sequence from animation or simulation software such as Houdini. For video, the user first exports the clip as a sequence of images. AnimUV+ uses the finished sprite sheet as its input.

The required frame count equals the desired FPS multiplied by the clip length in seconds. A two-second loop at 30 FPS needs 60 frames. If space is limited, a lower frame rate allows a longer loop to fit into the same number of cells.

### Setting up the sprite sheet

In an image editor, the user arranges the frames from left to right across each row, starting at the top left. Uniform cell dimensions keep the artwork aligned during playback.

For example, a 2048 × 2048 texture divided into 8 columns and 8 rows holds 64 frames at 256 × 256 pixels each. The first 60 cells hold the frames in playback order. At a fixed sheet size, adding more cells leaves fewer pixels per frame. This is most noticeable on large surfaces.

### Animated Normal Maps

An animated normal map uses the same grid and frame order as the color sheet. Users can use a normal sequence exported from simulation software. For video footage, another option is to generate a normal map from a grayscale height sheet with a tool such as NormalMap Online. Previewing the result on the mesh helps users identify highlights that appear as raised details.

## Preparing the model

### UVMapping Requirements

For **Single** and **Multi**, the user maps animated faces across the full 0–1 UV square in the 3D editor. This is the area that covers the entire texture. Static faces use the portion of the texture containing their artwork.

### Vertex Painting
The user paints the mesh before export and selects export settings that preserve its vertex colors.

**Single animation.** The user paints animated faces **black** and static faces **white**.

**Multi-animation.** The table lists the paint values for animated faces. The range numbers match the buttons in the **Multi** tab. Color values are on a scale from 0 to 1.

| Panel range | Red | Green |
|---|---:|---:|
| **1** | 0 | 0.00 |
| **2** | 0 | 0.33 |
| **3** | 0 | 0.66 |
| **4** | 0 | 1.00 |

For example, a prop mesh with two screens can use a single sheet. Paint the first screen with green at **0.00** and the second at **0.33**, then assign their frame ranges to **1** and **2** in the panel. Paint the surrounding area white to keep it static.

## Example Assets

There are two included example assets to help visualize what a finished set of files should look like. One is a prop (an animated wave) and the other is a building / submesh test with an animated jellyfish that includes animated transparency and emissives.