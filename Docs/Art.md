# Art

Where art goes in and how to set it. Everything here is set in the Inspector, without code.

## Files

- Images go in `Assets/CatchFish/Art/<area>/` (`Fish`, `Fishing`, `UI`, …). `Art/Placeholder/Square.png` is the
  grey square every placeholder uses.
- PNG, JPG, PSD, fonts and sounds are stored with Git LFS: run `git lfs install` once before committing.
- Import images as **Sprite (2D and UI)**. Anything that stretches (panels, buttons) needs 9-slice borders,
  set in the Sprite Editor, or its corners stretch too.
- Art is referenced from prefabs and ScriptableObjects, not from scenes, so a scene change and an art change
  don't collide in Git.

## Where each piece goes

| What | Where | Notes |
|-|-|-|
| Fish | `Settings/FishSkinCatalog.asset`: one entry per fish id (`f1`, `f2`, …) | Draw them facing right; the game mirrors fish swimming left. Set Pixels Per Unit to the image's height in pixels: the fish config's `size` then sets how tall it is. A new fish id without an entry shows up magenta. `f13` bomb fish, `f14` electric eel and `f15` shark are placeholder squares for now (dark, yellow, grey) |
| Home objects (wife, son, pug, apartment) | `Settings/HomeSkinCatalog.asset`: one entry per object id, with a sprite per level from level 0 | A level without a sprite keeps the last one before it; with none, the placeholder square tinted with the entry's color. Shown in the Home tab and the upgrade popup, aspect kept |
| Hover van, fisherman, turbines, rod | `Prefabs/Fishing/Surface.prefab` | `FishingSurfaceIntro` animates the van, roof landing and rod tip. Link it directly on `FishingController` and `Scenery` in the Fishing scene |
| Hook | `Prefabs/Fishing/HookVisual.prefab` | Centered on the hook |
| Water | `Scenery` in Fishing: **Water Material** (`Art/Fishing/FishingWater.mat`) | Shader renders the animated surface and depth gradient; shallow/deep/surface colors and darkest depth are Inspector fields. Van turbine impacts feed the material property block |
| Night sky and clouds | `Scenery`: **Sky Material**, **Cloud Material**, **Cloud Sprites** | `FishingNightSky.mat` renders the stars; cloud sprites drift behind the surface. Sky Color is the camera clear color, not the night sky artwork |
| Spy drone | `FishingDrone` in the Fishing scene, `Art/Fishing/SpyDrone.png`, `SpyDroneSurface.mat`, `TractorBeam.mat` | Drone, hover effects and tractor beam are client-side visuals |
| School | `Settings/SchoolSkinCatalog.asset`, `Prefabs/Hub/SchoolCorridor.prefab` | Each entry matches a server course ID and provides the teacher sprite, door icon and English decorative blackboard topic. Course titles and capacities come from server config. Missing art uses the course title without a course-specific illustration. The corridor pages through the configured courses and the classroom reuses student sprites for additional seats |
| Apartment ambience | `HomeApartmentVisuals` in Hub, `Art/Hub/HubCity.mat` and `Art/Hub/UpgradeEffects/` | Couch sprites, room-level effects and ambient shaders are configured by level. Profile the full-screen `HubCity` and `HubUpgradeAmbience` shaders on Android before release |
| Fishing line | `Hook` in the Fishing scene → Line | Color, width, and the rod tip it hangs from (match it to the rod in `Surface.prefab`) |
| Quest, gear and daily reward cards | `Prefabs/Hub/QuestItem`, `GearUpgradeItem`, `DailyRewardDay` | Styling the prefab restyles every card. Daily day colors (claimed, next, later) are fields on `DailyRewardDay` |
| Hub, popups, tab bar | The Hub scene's `UI` canvas | For a background, add a stretched Image as the canvas's first child |
| Loading and startup error screen | `Prefabs/App/RootScope.prefab` → Loading Screen | |

## Draw order in the Fishing scene

Sorting Order on the SpriteRenderers, back to front: night sky -20, clouds -19, water -10, fish 1, line 2, hook 3,
surface artwork in the foreground (see `Surface.prefab` for its individual layer orders).

## Text

UI text uses TextMesh Pro with LiberationSans, which has no reliable Cyrillic: Russian text needs another font
with a TMP font asset. `LiberationSans SDF - Fallback.asset` changes by itself whenever new characters are drawn;
don't commit it with art changes.

## Visual previews

Use the CatchFish editor menu to open the offline fishing preview or any apartment level. It reads `Server/content/game_config.json` and uses a disposable, in-memory profile. Tutor recruitment and home upgrade steps update visual state without charging resources; all home prerequisite quests are marked complete. Gear purchases, quest completion, daily rewards, account linking and persistence require the real backend. For gameplay and economy testing, use the normal Bootstrap flow with a local server.

To rename a course, change its `title` in the server configuration, not the client or the catalog. Commit the reviewed config and have the server maintainer deploy it.
