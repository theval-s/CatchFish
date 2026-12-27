# Art

Where art goes in and how to set it. Everything here is set in the Inspector, without code.

## Files

- Images go in `Assets/CatchFish/Art/<area>/` (`Fish`, `Fishing`, `UI`, …). `Art/Placeholder/Square.png` is the
  grey square every placeholder uses.
- PNG, JPG, PSD, fonts and sounds are stored with Git LFS: run `git lfs install` once before committing.
- Import images as **Sprite (2D and UI)**. Anything that stretches (panels, buttons) needs 9-slice borders,
  set in the Sprite Editor, or its corners stretch too.
- Reusable art belongs in prefabs and ScriptableObjects. The two scenes share the equipment catalog.

## Where each piece goes

| What | Where | Notes |
|-|-|-|
| Fish | `Settings/FishSkinCatalog.asset`: one entry per fish id (`f1`–`f15`) | Face right. Set Pixels Per Unit to image height. Fit **Body** to the visible torso and **Mouth Position** to the bite point, both normalized from the bottom left. Special species: Bomb Fish (48×40), Electric Eel (80×32), Shark (80×48). Set weight, airborne health and movement in `FishBehaviorCatalog.asset`. |
| Equipment | `Settings/EquipmentArt.asset`, `Art/Equipment/` | Sprite and gun sound names match the item IDs in `Scripts/Model/Equipment.cs`. Use point filtering and Pixels Per Unit equal to sprite height. Line spools share a 52×52 canvas. Rods point right, with the tip near (125, 10) from the top left of a 128×32 canvas. |
| Drill and fan | `Art/Equipment/`, `HookToolView`, Fishing → UI → Run Screen → Drill | Use **40 PPU** for these attachments. The drill and auger have separate shop icons and small hook motors (`-head`), two shared bit frames and a looping `drill.wav`. The fan uses `second-wind.png` and `second-wind.wav`. Its charge light lines up with the green indicator on the housing. |
| Shop | Hub → UI → Tackle Panel → Window | The background uses `store.png` with its sign baked in. `GearShopView` swaps the main display and the shelf icons. The shop also opens from the fisherman. |
| Home objects (wife, son, pug, apartment) | `Settings/HomeSkinCatalog.asset`: one entry per object id, with a sprite per level from level 0 | A level without a sprite keeps the last one before it; with none, the placeholder square tinted with the entry's color. Shown in the Home tab and the upgrade popup, aspect kept |
| Hover van, fisherman, turbines, rod | `Prefabs/Fishing/Surface.prefab` | `FishingSurfaceIntro` animates the van, roof landing and rod tip. Link it directly on `FishingController` and `Scenery` in the Fishing scene |
| Hook | `Prefabs/Fishing/HookVisual.prefab` | Align **Bend Center** and **Bend Radius** on the Fishing scene's `Hook` with the curved metal. These set both the contact area and the arc where mouths attach. |
| Water | `Scenery` in Fishing: **Water Material** (`Art/Fishing/FishingWater.mat`) | Shader renders the animated surface and depth gradient; shallow/deep/surface colors and darkest depth are Inspector fields. Van turbine impacts feed the material property block |
| Night sky and clouds | `Scenery`: **Sky Material**, **Cloud Material**, **Cloud Sprites** | `FishingNightSky.mat` renders the stars; cloud sprites drift behind the surface. Sky Color is the camera clear color, not the night sky artwork |
| Spy drone | `FishingDrone` in the Fishing scene, `Art/Fishing/SpyDrone.png`, `SpyDroneSurface.mat`, `TractorBeam.mat` | Drone, hover effects and tractor beam are client-side visuals |
| School | `Settings/SchoolSkinCatalog.asset`, `Prefabs/Hub/SchoolCorridor.prefab` | Each entry matches a course ID in `Resources/LocalGame.json` and provides the teacher sprite, door icon and English decorative blackboard topic. The corridor pages through the configured courses and the classroom reuses student sprites for additional seats |
| Apartment ambience | `HomeApartmentVisuals` in Hub, `Art/Hub/HubCity.mat` and `Art/Hub/UpgradeEffects/` | Couch sprites, room-level effects and ambient shaders are configured by level. Profile the full-screen `HubCity` and `HubUpgradeAmbience` shaders on Android before release |
| Fishing line | `Hook` in the Fishing scene → Line | Color, width, and the rod tip it hangs from (match it to the rod in `Surface.prefab`) |
| Quest and daily reward cards | `Prefabs/Hub/QuestItem`, `DailyRewardDay` | Daily rewards are disabled in the bundled config. |
| Hub, popups, tab bar | The Hub scene's `UI` canvas | For a background, add a stretched Image as the canvas's first child |
| Loading and startup error screen | `Prefabs/App/RootScope.prefab` → Loading Screen | |

## Draw order in the Fishing scene

Sorting Order on the SpriteRenderers, back to front: night sky -20, clouds -19, water -10, fish 1, line 2, hook 3,
surface artwork in the foreground (see `Surface.prefab` for its individual layer orders).

The whole catch launches together at fixed camera scale. **Launch Height** on `FishingController` sets the
rise of a medium fish. Light fish rise 30% higher and heavy fish 25% lower. Springs multiply that first rise.
From 4 to 16 fish, **Large Catch Gravity Multiplier** eases the rise, the weight classes separate in time,
and individual height variation increases from 15% to 20%. Fish fall at up to 5.6 m/s. A surviving hit
reverses a fall. The camera follows the lowest fish and eases high targets toward the top of the view
without changing sprite sizes. Aiming and blast damage use the displayed positions.

## Hook controls

The line sets reach. **Descent Speed Cap** and **Ascent Speed** on `FishingController` control the location.
The hook starts at 4.9 m/s, reaches 11 m/s at 200 m and reels in at 10.8 m/s after the turnaround.
With a drill equipped, hold a second finger, press the fuel gauge, or hold the right mouse button to
cut through fish while descending. The motor runs at 15 m/s for at least 0.2 s per tap, fuel permitting.
Second Wind automatically zaps the first unprotected non-shark contact and gives 0.35 s to clear the school.
Sharks bypass the fan. Both tools reset every run. Fish removed by either attachment give no rewards or penalties.

## Text

UI text uses TextMesh Pro with LiberationSans, which has no reliable Cyrillic: Russian text needs another font
with a TMP font asset. `LiberationSans SDF - Fallback.asset` changes by itself whenever new characters are drawn;
don't commit it with art changes.

## Visual previews

Use the CatchFish editor menu to preview fishing or any apartment level. Previews use a disposable profile. Hub preview starts with spending money, reputation and completed home prerequisites so all equipment and apartment levels can be tried. The same prices and gameplay rules apply in normal play.

Normal Play starts from Bootstrap and uses `Assets/CatchFish/Resources/LocalGame.json` and the device profile under `Application.persistentDataPath/CatchFish.Local`. There is no server setup or account sign-in. Only normal play persists progress across launches.
