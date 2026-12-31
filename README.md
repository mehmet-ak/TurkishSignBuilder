# Turkish Sign Builder

![Turkish Sign Builder](Properties/Thumbnail.png)

**[Download on Paradox Mods](https://mods.paradoxplaza.com/mods/174679/Windows)** · Version 2.0.0

Turkish Sign Builder is a mod for Cities: Skylines II. It lets you design road signs in the style of the Turkish General Directorate of Highways (KGM) and place them in your city as full 3D objects. You write the text, and the sign, its support and its proportions are generated for you.

## Features

- **Auto Sign:** click a road and the mod suggests the sign that belongs there. It reads the road ahead, picks the sign type and the support, and fills in real destinations from your city. The suggestion stays in place as a 3D preview: change anything in the panel, then confirm it. If no sign fits, it tells you why.
- **KGM rules built in:** Auto Sign chooses between lane signs, exits, distances, town entries and tunnel or bridge names. Destinations of another road class get a box in their own colour.
- **Blue or green motorways:** suggested motorway signs are blue by default. Switch to green with one click next to the suggestion, or in Options. Roads with a code such as O-4 or D-100 in their name always get the right colour.
- **Lane guidance:** if the road splits again within 1 km, names are placed side by side in the order of the coming split, so each driver finds the right lane.
- **Five sign types:** Lane Overhead (1-4 independent panels side by side, over up to 6 lanes), Exit Diverge, Distance (km), Town Entry / Exit (KGM B-9 and B-10, with optional population and elevation) and Tunnel / Bridge / Viaduct name signs with an optional length panel.
- **Six supports:** Full Gantry, L-Cantilever, T-Cantilever for medians, Twin Post, Single Post and a Bridge Mount without poles. Gantries adapt to the width of the road.
- **Four road classes:** Motorway Green, State Road Blue, Urban White and Tourist Brown (`#7A4F1F`), which can also be combined as boxes on one sign.
- **Route badges, exit plates, arrows and 17 pictograms,** for example `[airport]`, `[hospital]` or `[bus_station]`. All Turkish characters are supported.
- **Readable at night:** sign faces behave like reflective material. Choose Off, Low or High under Night Brightness in Options.
- **Bridges and viaducts:** on elevated roads the posts stand on the deck, inside the parapets. The concrete base can be short, reach down to the ground or be chosen automatically.
- **City streets, sound barriers and sunken roads:** on streets with building lots the posts stand on the sidewalk, next to a sound barrier suggested signs hang above the road, and in a cutting signs stay between the walls.
- **Fine-tuning:** adjust height, sideways position and angle in small steps, before or after placing.
- **Presets:** five ready-made KGM designs, plus your own designs saved by name and available in every city.
- **Live preview** while you type, on the panel and at the cursor.
- **Edit at any time:** select a placed sign to change, move, copy or delete it.
- **Read Road:** click a road to see the next junction and where each exit leads: districts, roads, tunnels, bridges and outside connections, with distances. It only shows information.
- **Light on memory:** identical signs share their textures and meshes.
- **English and Turkish interface.** Switch with TR | EN in the panel header or in Options.

## How to Use

1. Open the panel with the sign button at the top left of the screen.
2. Press **Auto Sign** and click a road. Check the suggestion, change it in the panel if you like, then press **Confirm** or Enter.
3. To design a sign yourself, choose a support and a template or start from **Presets**, fill it in, press **Place** and click a road. The sign aligns itself with the road; on open terrain it stands freely.
4. Press **R** to turn the sign, or to get a suggestion for the other direction of a two-way road. Use **Fine-Tuning** to adjust its position. Right click or Esc goes back one step.
5. Press **Select / Edit** and click a sign to change it later.
6. To see where a road leads, press **Read Road** and click it, or press **Read From Selected Sign**. **Flip** reads a two-way road in the other direction.

## Save-Safe

Signs are stored separately from the city's own objects, and roads and buildings are never modified. Your presets are kept in a file of their own (`ModsData/TurkishSignBuilder/presets.json`), not in the city.

| Situation | Result |
| --- | --- |
| You load a city saved with an older version of the mod | All signs are kept and stay where you placed them. Presets and settings from every 1.x version work too. Motorway and state road signs get the improved lettering of 2.0. |
| You load a city without the mod | The city loads normally, just without the signs. |
| You do **not** save while the mod is missing | All signs return when you reinstall it. |
| You **do** save without the mod | The signs are permanently removed from that save. |

## Architecture

Everything on a sign is described by one data model, `SignConfig` in `Domain/`. The rest of the mod turns it into pictures, meshes and save data.

- **2D engine (`Rendering/`):** plain C# with no Unity dependency. It reads the TrueType fonts and SVG pictograms, lays out the sign and draws it to a bitmap, so signs can be rendered and checked without starting the game.
- **Procedural 3D (`Geometry/`):** supports and plates are generated in code; there are no pre-made models. Identical signs share their meshes and textures, which are freed when the last sign using them is gone. The geometry is plain C# as well, and only `Geometry/Unity/` creates Unity meshes, materials and textures.
- **Road topology (`Topology/`):** plain C# that finds the first decision point ahead of a sign, sorts the legal exits by direction and searches for the destinations behind each one. Only `Systems/RoadGraphReader.cs` reads the game's roads, once per request: up to 2.5 km on every road, then up to 15 km along motorways and main roads to find outside connections.
- **Suggestions (`Suggestion/`):** plain C# that turns the road report into one sign or a reason for not suggesting any. The rules cover structure names, exits, junctions, town entries and distances; colours, boxes, columns, lane shares and the support follow from the road, and a sign whose letters would be too small is never suggested.
- **Isolated saving (`Systems/SignSaveSystem.cs`):** all signs live in the system's own versioned data block. The current format is version 4, and versions 1-3 can still be read. No components are added to the game's entities, so the game can skip the block when the mod is missing. A damaged sign is skipped on its own instead of breaking the save.
- **Interface (`UI/`):** a React and TypeScript panel that talks to the C# side through the game's UI bindings.

Code comments and [CLAUDE.md](CLAUDE.md), the detailed development notes, are in Turkish.

## Building & Testing from Source

### Requirements

- Windows and Cities: Skylines II with its official modding toolchain, installed from the game's Options menu. The toolchain sets the `CSII_*` environment variables that the project uses.
- .NET SDK 8 or later
- Node.js 18 or later

### Build

Run this in the project root:

```powershell
dotnet build -c Release
```

This compiles the C# code, installs the npm packages if they are missing, bundles the interface with webpack and copies the mod to the game's local `Mods` folder. Debug and Release use the same folder, so do not build both at the same time.

To rebuild only the interface:

```powershell
cd UI
npm ci
npm run build
```

### Offline tests

The tools in `Tools/` check the mod without starting the game. Build the mod first, then the tools:

```powershell
foreach ($tool in "SignPreview", "GeometryCheck", "GraphCheck", "SuggestCheck", "SaveCheck", "BindingCheck", "MonoCheck") {
    dotnet build "Tools/$tool" -c Release
}
```

| Tool | What it does |
| --- | --- |
| `SignPreview` | Draws sample signs to PNG files. `--aliases` checks that the English and Turkish pictogram names give the same picture, `--lettering` measures the weight and spacing of the letters. |
| `GeometryCheck` | Checks supports, plates, alignment with the road, elevated roads, bases, fine-tuning and click detection. `--render <folder>` also draws the models. |
| `GraphCheck` | Checks the road reading on artificial road networks: exits, forks, roundabouts, tunnels, districts, dense cities and distant outside connections, plus 1,500 random networks compared with a separate shortest-path search. `--print` shows the reports. |
| `SuggestCheck` | Checks the suggested signs: rules, colours, columns, supports, lane shares up to 6 lanes, readings taken from the game and 1,500 random reports. Every suggested sign is also laid out and built in 3D. `--render <folder>` draws them. |
| `SaveCheck` | Checks the save format, including damaged and unknown data, saves from every earlier format, and the sharing of textures and meshes in a city with 500 signs. |
| `BindingCheck` | Checks the UI bindings, the road report, the references to the game's assemblies, presets, settings and language switching. |
| `UiCheck` | Opens the built panel in headless Chrome at 1920x1080 in both languages and checks for overflow, overlaps and focus errors. Needs Node.js 22 or later and Chrome. |
| `MonoCheck` | Runs the other tools on the game's own Mono runtime. `SaveCheck` and `BindingCheck` need it. |

```powershell
$mod = "bin/Release/net48/TurkishSignBuilder.dll"
$mono = "Tools/MonoCheck/bin/Release/net8.0/MonoCheck.exe"

& "Tools/SignPreview/bin/Release/net48/SignPreview.exe" "Tools/SignPreview/output"
& "Tools/SignPreview/bin/Release/net48/SignPreview.exe" --aliases
& "Tools/SignPreview/bin/Release/net48/SignPreview.exe" --lettering
& "Tools/GeometryCheck/bin/Release/net48/GeometryCheck.exe"
& "Tools/GraphCheck/bin/Release/net48/GraphCheck.exe"
& "Tools/SuggestCheck/bin/Release/net48/SuggestCheck.exe"
& $mono "Tools/SaveCheck/bin/Release/net48/SaveCheck.exe" $mod
& $mono "Tools/BindingCheck/bin/Release/net48/BindingCheck.exe" $mod "UI/src/bindings.ts"
node Tools/UiCheck/run.js
```

## AI Disclosure

This mod was developed with the help of an AI coding assistant (Claude), which was used for the code, the interface texts, the mod description, this README and the thumbnail layout. The screenshots on the mod page are taken in the game, and the mod was tested in the game by the author.

## License

The source code is released under the [MIT License](LICENSE). Bundled third-party assets keep their own terms: the Overpass fonts in `Resources/Fonts` are © 2016 Red Hat, Inc. and licensed under the [SIL Open Font License 1.1](https://openfontlicense.org), and the road sign pictograms in `Resources/Icons` are not covered by the MIT License.

## Disclaimer

This is an unofficial fan project and is not affiliated with KGM. The signs are made for use in the game only.

## Türkçe

KGM standartlarında 3D yol tabelaları tasarlayıp Cities: Skylines II şehrinize yerleştirin: tam portal, L ve T konsol, çift ve tek direk, köprü montajı. Modu [Paradox Mods](https://mods.paradoxplaza.com/mods/174679/Windows) üzerinden indirebilirsiniz.

- Akıllı Öneri: bir yola tıklayın; mod ilerideki yolu okur, KGM kurallarına göre levhayı ve taşıyıcıyı seçer, şehrinizdeki gerçek hedefleri yazar ve yerinde 3D önizleme olarak gösterir. Panelden değiştirip onaylayın.
- Otoyol önerileri varsayılan olarak mavidir, tek tıkla yeşile döner. Hedefler 1 km içindeki sonraki ayrıma göre yan yana dizilir.
- 6 şeride kadar levhalar; parselli caddede kaldırıma, ses bariyerinde yolun üstüne, batık yolda duvarların içine yerleşim.
- Şerit, çıkış, mesafe, yerleşim giriş/çıkış (B-9/B-10) ve tünel/köprü/viyadük levhaları; otoyol, devlet yolu, şehir içi ve turistik renkler.
- Gece okunabilen levhalar (Kapalı, Düşük, Yüksek), viyadük tabliyesine oturan ayaklar, ince ayar, hazır ve kendi kaydettiğiniz şablonlar.
- Yoldan Oku: bir yola tıklayınca ilerideki kavşak, çıkışlar ve her çıkışın götürdüğü ilçe, yol, tünel, köprü ve şehir dışı bağlantılar mesafeleriyle görünür. Yalnızca bilgi verir.
- Arayüz Türkçe ve İngilizcedir; panel başlığındaki TR | EN düğmesiyle değiştirilir.
- 1.x sürümlerinin kayıtları, şablonları ve ayarları aynen çalışır.
- Mod kaldırılırsa kayıt bozulmadan açılır. Modsuzken üzerine kaydetmezseniz tabelalar mod geri yüklendiğinde geri gelir; modsuz kaydederseniz kalıcı olarak silinir.
- Kaynak kod MIT lisanslıdır. Mod, yapay zekâ kodlama asistanı (Claude) yardımıyla geliştirilmiştir.

Bu resmî olmayan bir hayran projesidir ve KGM ile bağlantısı yoktur.
