# Picture to blueprint

Choose **Picture to blueprint…** in the Windows Block placer and pick a local PNG or JPEG. Capri turns it into a one-block-deep upright mosaic with up to 16 blocks along each side. The preview uses the workshop’s available material colours. Mostly transparent areas stay empty, and the blueprint is cropped to its occupied blocks.

Rotate the preview, choose **Save preview…** to write whole-block version 1 JSON, or choose **Place** and confirm to add the mosaic to the plot. Cancel returns to the previous preview when one was open. Making, rotating or saving a preview leaves your plot and recording intact.

## Make it interactive

1. Build on the plot, load a blueprint or preview a picture. Choose **Make interactive…** and save the HTML file. An open preview takes priority over the plot, including any rotation you applied. Your plot and build recording stay untouched.
2. Open the file in a browser. Drag or use the arrow keys to orbit. Choose **On open** or **On tap** to edit that sequence. Add, remove or reorder up to 16 actions per sequence. Set a duration for each, then press **Play**. Tap the build or focus it and press Enter to run the tap sequence. Escape stops playback. Reduced motion disables automatic playback.
3. Choose **Save interactive page** for a new offline copy with your changes. **Save JSON** keeps the blocks and both sequences as data you can load from **Open JSON** in another copy of the page. Keep the original block blueprint if you also want to place it in the desktop workshop.

The page includes the name, block colours, positions, actions and the built-in player. It keeps the source photo out of the file. Like any web page, an HTML file can contain code. Only open HTML from a source you trust. Use JSON to exchange data between editors.

The player builds two event sequences with YunoTheAlien’s shared blueprint engine. It accepts whole-block version 1 builds and the editor’s own JSON. It does not run scripts or arbitrary graphs from imported files.
