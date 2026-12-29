# Dr. FixBoi®’s Clay Visualizer

Preview clay 3D prints from G-code in a ’90s-inspired browser lab. [Open the live visualizer](https://heyvian.github.io/dr-fixboi-clay-visualizer/)

## What the app does

- **Load and inspect G-code.** Start with the built-in sample vase or drop in a file up to 64 MB. Orbit and zoom the model to examine individual beads. The parser handles linear moves, XY arcs, absolute and relative coordinates and extrusion, inch and millimeter units, coordinate resets, and M101/M103-style extrusion. It can infer deposition from horizontal print moves when extrusion commands are absent.
- **Replay the toolpath.** Select **Toolpath** to watch clay build in the selected simulation quality. **Fast** and **Accurate** replay their respective beads, following the nozzle and showing estimated print time from G-code feed rates and pauses. **VIC** with gravity on replays the strand simulation, including sag, tears, and settling. Select Toolpath again to return to the previous view.
- **Check print placement.** When the center of the deposited toolpath’s XY bounds is more than 50 mm from `X0 Y0`, a **High Alert** frames the viewport. A 10 mm red ring with an 8 mm gap around the footprint has an arrow and label showing the direction and distance from the origin. A solid red disk shows the estimated gap between the bottom of a raised print and `Z0`. Placement uses the layer height declared in supported G-code settings, preferring the first-layer value. With no declared height, it estimates half the nozzle diameter. Travel moves are ignored. The flat red markings and lettering both tint the canvas weave in Render. Other checks flag out-of-order layers, deposition below the bed, skipped arcs, and inferred extrusion.
- **Adjust deposition.** The default nozzle is 4 mm. The viscosity slider is a relative runny-to-stiff scale for tuning bead shape and mobility based on how your clay prints. The gravity switch enables or disables sag and compression. **Fast**, the default, estimates gravity effects from nearby support and unsupported span length. **Accurate** uses finer deposition samples, extrusion amounts where available, contact with earlier beads, lateral spreading, and yield-stress flow along the bead. **VIC** adds experimental failure analysis and a replay.
- **Measure and compare firing.** **Dimensions** labels length, width, and height in the viewport. Choose a clay body to compare estimated greenware and unglazed cone 6 oxidation finishes. The size table compares printed and fired measurements. **Shrinkage overlay** shows a ghost of the as-printed vessel around the fired model and labels both sets of dimensions.
- **Render the finish.** **Render** adds textured clay and a canvas work surface with a sponge, double-ended trimming tool, and 30 cm ruler at real-world scale. High render quality adds sampled softbox shadows, accent lights from varied angles, and finer color, roughness, and normal detail. Render quality is independent of simulation quality.
- **Export with FAWN.** The **Form Archive for Workshop Needs** exports the **Print preview** or the settled **VIC collapse** as binary STL, tessellated STEP (AP242), or textured OBJ. VIC collapse is available when VIC predicts a collapse with gravity enabled. It includes fallen clay, caps torn and unfinished bead ends, and excludes the rest of the planned toolpath after deposition stops. For either geometry, choose **Pre-fired** for as-printed dimensions or **Fired** to apply the selected clay body’s shrinkage. Geometry uses millimeters with the base at `Z0`. Slicers may need to merge intersecting bead volumes. Unzip the OBJ package before importing it. It contains the OBJ, MTL, and tileable PNG maps for base color, roughness, tangent-space normals, and an alternate height/bump channel. The maps reproduce the selected clay finish as 2D textures. Load the roughness, normal, and bump maps as non-color data if your importer asks.
- **Keep files and settings local.** A browser worker reads and simulates G-code on your device. The browser remembers settings locally. The preview requires WebGL 2.

## Live Grasshopper preview

[Download and follow the quick setup guide](https://heyvian.github.io/dr-fixboi-clay-visualizer/grasshopper/)

The plug-in targets Rhino 8.21 or later for 64-bit Windows running .NET 8. Version 0.3.2 supports G-code up to 64 MB. The thumbnail fills the tile when you resize it and renders at a higher resolution as you zoom in on the Grasshopper canvas. [Download the plug-in](https://heyvian.github.io/dr-fixboi-clay-visualizer/grasshopper/ClayVisualizer-Grasshopper-Windows.zip?v=0.3.2) · [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/en-us/microsoft-edge/webview2/)

1. In Grasshopper, open **File → Special Folders → Components Folder**. Extract the ZIP and copy its `ClayVisualizer` folder into that folder. If Windows shows **Unblock** on the downloaded ZIP’s Properties dialog, apply it before extracting. Restart Rhino.
2. Add **Live Clay Visualizer** from the **Clay Visualizer → Preview** tab. Wire a Panel containing G-code or a list of G-code lines into **G-code**. Wire a Boolean Toggle into **Live** and set it to **True**.
3. Change the definition or the panel text to update the thumbnail. Drag the image to orbit. Drag the lower-right grip to resize it. Grasshopper saves the size with the definition.
4. Click **Open full preview** below the image to zoom or adjust settings in the full window. Closing it returns to the live thumbnail. Set **Live** to **False** to stop the preview.

When upgrading, close Rhino and replace the entire installed `ClayVisualizer` folder with the one from the new ZIP. Keep its `preview` subfolder with the component.

The window loads Clay Visualizer from GitHub Pages. G-code passes directly from Grasshopper into the embedded browser and the preview runs on your computer. Fast is useful while editing, and VIC takes longer to process complex paths.

The component source is in [`grasshopper/`](grasshopper/). Build the ZIP with the .NET 8 SDK using `dotnet build grasshopper/ClayVisualizer.Grasshopper.csproj -c Release -t:PackageGrasshopper`.

## VIC · Experimental

**Viscoplastic Instability & Collapse** follows the deposition order and estimates where freshly printed clay loses support. Select **VIC** with gravity on. **Hotspots** colors the original toolpath by the number of material cases that fail at each sampled bead section. **Settled** shows the final simulated shape. **Demonstrate** follows the nozzle at the selected viscosity. Scrub through the replay to see clay stretch, tear, and settle. **Load overhang sample** loads a wall with a widening middle that lets you see those stages.

- The solver estimates bead footprints, finds contact with earlier deposits, and transfers self-weight through those contacts. It tests compression, eccentric loading at overhangs, and the bending and sag of supported spans and cantilevers. Span deflection grows approximately with the fourth power of span length. [Clay paste rheology and printability](https://doi.org/10.1016/j.addma.2020.101335) [Experimental study of spanning filaments](https://doi.org/10.1021/la0257135)
- VIC uses G-code feed rates and dwell commands to estimate bead age, with a 25 mm/s default feed where timing is absent. The model assumes a wet density of 1,850 kg/m³. The viscosity slider jointly sets initial yield stress (610–6,710 Pa), elastic modulus (6.5–116.5 kPa), and Herschel–Bulkley consistency (360–2,160 Pa·sⁿ at a flow exponent of 0.6). One tested printing clay reached yield at 3,300 Pa. Published ceramics measurements vary with the formulation, and these inputs are exploratory. A saturating age term estimates recovery after extrusion. [Measured clay yield stress](https://www.mdpi.com/1996-1944/16/18/6253) [Measured flow curves for extruded materials](https://utw10945.utweb.utexas.edu/sites/default/files/2018/161%20NonlinearandLinearizedGrayBoxModelsofDirect.pdf) [Time-dependent ceramic ink rheology](https://www.nature.com/articles/s41598-017-06115-0)
- The seven cases range from 56% to 165% of the nominal yield stress and stiffness. A hotspot with 7/7 agreement failed in every case under those assumptions. A bead with no failure recorded may have been beyond the cutoff in one or more cases. The agreement is a sensitivity check. The replay and settled view use the nominal case.
- Low strands can sag onto the plate or earlier clay and continue to carry later deposits. Local tears leave defects. For a longer gap, VIC checks whether the nozzle can resume soon on an existing load-bearing section. Deposition stops if the gap is too long to recover.
- VIC targets roughly a quarter-nozzle-diameter sample spacing and caps complexity for longer files. It checks the unsupported end of the strand at each new sample and runs full load checks at intervals, during pauses, and when that end is likely to fail before reaching more support. The solver and replay use the same G-code timestamps.
- Yielded strands transfer tension through their connected length. The solver estimates permanent extension using an effective tensile yield threshold and a shear-thinning flow law. Cross-sectional area decreases as the strand elongates. Rupture occurs at a persistent neck, and nearby samples share tension over a nozzle-scale distance. The replay and collapse exports show tapered torn ends. Pressure redistributes volume along intact strands, and fallen clay spreads on contact. [Elastoviscoplastic filament stretching](https://doi.org/10.1039/D3SM00143A) [Clay overhang experiments](https://www.sciencedirect.com/science/article/abs/pii/S235271022502995X)
- VIC is experimental. The reduced strand model approximates contact and tension. Predicting a particular clay batch requires measured rheology and comparison with physical prints. WASP's workshop consistency check looks for a strand that droops slowly while keeping its shape. [WASP consistency guide](https://www.3dwasp.com/en/faq/how-to-tell-that-clay-is-ready-to-be-used-for-printing/)

## Clay presets and shrinkage sources

PSH Dark Granite is the default and uses PSH’s published 12.5% total cone 6 shrinkage. The Plainsman presets apply the midpoints of each published wet-to-dry and dry-to-fired shrinkage range in sequence. The pictured finishes and dimensions are estimates. [PSH Dark Granite](https://psh.ca/products/20kg-psh-dark-granite-clay-cone-6) · [Plainsman M340](https://www.plainsmanclays.com/product/m340/) · [M340S](https://www.plainsmanclays.com/product/m340s/) · [M370](https://www.plainsmanclays.com/product/m370-2/) · [M390](https://www.plainsmanclays.com/product/m390/) · [Polar Ice](https://www.plainsmanclays.com/product/polarice/)

## Libraries and type credits

- Three.js and its add-ons power the WebGL scene, orbit controls, studio rendering, mesh geometry, and STL export. [Three.js](https://threejs.org/) · [MIT license](pages-assets/licenses/three.txt)
- fflate by Arjun Barrett ships with Three.js. It compresses FAWN’s PNG textures and packages textured OBJ exports. [fflate](https://github.com/101arrowz/fflate) · [MIT license](pages-assets/licenses/fflate.txt)
- Vite builds the static site and bundles the simulation and export workers. [Vite](https://vite.dev/) · [MIT license](https://github.com/vitejs/vite/blob/main/LICENSE.md)
- Fontsource packages the fonts for local serving. Archivo Black is by the Archivo Black Project Authors (Omnibus-Type), DM Sans by the DM Sans Project Authors, and IBM Plex Mono by IBM. [Fontsource](https://fontsource.org/) · SIL Open Font License 1.1 for [Archivo Black](pages-assets/licenses/archivo-black.txt), [DM Sans](pages-assets/licenses/dm-sans.txt), and [IBM Plex Mono](pages-assets/licenses/ibm-plex-mono.txt)
- GitHub Pages hosts the app and GitHub Actions checks that the published files match the source build. See the lockfile for the full dependency inventory. [Pages workflow](.github/workflows/pages.yml) · [Package lockfile](package-lock.json)
- The live desktop component uses the McNeel Grasshopper SDK and the Microsoft Edge WebView2 SDK. The download includes Microsoft's WebView2 license and notice. [Grasshopper SDK](https://developer.rhino3d.com/guides/grasshopper/) · [Microsoft Edge WebView2](https://developer.microsoft.com/en-us/microsoft-edge/webview2/)

## Run locally

Use Node.js 24 or another version supported by Vite.

```sh
npm ci
npm run dev
```

Run `npm test` for the G-code and simulation checks and `npm run build` to generate the static site in `dist/`.

## GitHub Pages

GitHub Pages serves the built app from the root of the `main` branch. Run `npm run build:pages` after editing the app and commit the updated `index.html` and `pages-assets/` with your source changes. The workflow verifies the tests and checks that the committed site matches the build.

---

<sub>Made by Vian Esterhuizen, who supplied the concept, feature ideas, and design direction. OpenAI Codex in ChatGPT implemented Vian’s specifications.</sub>
