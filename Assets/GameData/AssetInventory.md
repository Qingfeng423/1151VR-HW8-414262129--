# Asset Inventory

Scan date: 2026-12-26. Source assets were inspected in place; source files were not moved or replaced.

## Relevant visual assets

| Asset | Dimensions / import observation | Identified use | Planned use |
| --- | --- | --- | --- |
| `Assets/flag-a.png` | 64 x 72 px PNG; Sprite (Multiple); source sheet contains grouped flags | Original flag sheet | Source for the isolated single flag |
| `Assets/GameData/SingleFlag.png` | 17 x 49 px PNG, cropped from an isolated flag in `flag-a.png` | One pennant and pole, no adjacent flags | Goal flag imported as a single Sprite |
| `Assets/Pixel Skies DEMO/Pixel Skies 1920x1080px (Full HD)/demo01_PixelSky_1920x1080.png` | 1920 x 1080 px PNG; Sprite (Single), PPU 100, bilinear filter | Full-screen demo sky | Not used; the tower uses the pixel parallax layers below |
| `Assets/Pixel Skies DEMO/Pixel Skies 1920x1080px (Full HD)/demo02_PixelSky_1920x1080.png` … `demo06_PixelSky_1920x1080.png` | Each 1920 x 1080 px PNG | Alternate full-screen backgrounds | Not selected for this level |
| `Assets/Pixel Skies DEMO/Pixel Skies 240x135px/` | `demo01` through `demo06`, each 240 x 135 px | Low-resolution background versions | Not selected |
| `Assets/Pixel Skies DEMO/Parallax Pixel Skies 240x135px/Demo 01 Parallax Pixel Sky/` | Three 240 x 135 px layers; layer 01 is opaque sky, layers 02/03 include transparency | Pixel-art sky and cloud depth layers | Used as tiled background sprites with independent vertical parallax factors; source images retain their original proportions |
| `Assets/cloud/Clouds Pack v07/Texture/Clouds_v07.png` | 4096 x 4096 px PNG; uniform pale-blue texture used by the package material | Material texture for 3D cloud meshes | Retained as the source material texture; the final 2D platforms use silhouettes baked from the supplied mesh geometry |
| `Assets/cloud/Clouds Pack v07/Texture/SkyBox.png` | 4096 x 4096 px PNG; Default texture import | 3D skybox texture | Not used in the 2D scene |
| `Assets/cloud/Clouds Pack v07/Prefabs/Clouds_v07_01.prefab` … `_15.prefab` | 15 prefab assets with MeshFilter and MeshRenderer, no 2D colliders; package material uses URP/Lit | 3D cloud meshes | GameScene retains prefab instances as source references and displays the baked Clouds_v07_02 mesh silhouette with a SpriteRenderer; each platform has its own BoxCollider2D |

## Character and animation candidates

| Asset family | Observed contents | Decision |
| --- | --- | --- |
| `Assets/DragonEx_Free/character/yellow1.psb` | Layered PSB source for Yellow1 | User selected DragonEx Yellow1 as the game player. |
| `Assets/DragonEx_Free/prefab/Yellow1.prefab` | Yellow1 character prefab with Animator, rig and SpriteSkin hierarchy; includes an unrelated demo attack script and IK solvers | Configured for the GameScene player. On build, the builder removes the demo attack and IK components while retaining the character rig and SpriteSkin. |
| `Assets/DragonEx_Free/Animation/Yellow1/idle.anim` and `Move.anim` | Yellow1 idle and movement clips with rig-relative animation paths | Used by the project Animator Controller as Idle and Walk motions, controlled by bool `isWalking`. No `cat_walk1/2/3` frames were found. |
| `Assets/DragonEx_Free/character/yellow2.psb`, `yellow3.psb`, matching prefabs and animation folders | Additional DragonEx characters with their own animation clips | Not used; Yellow1 was selected by the user. |

## Other scanned images

| Asset | Dimensions | Identified use | Planned use |
| --- | --- | --- | --- |
| `Assets/DragonEx_Free/other/scenes.png` | 1536 x 1024 px | Multi-scene illustration / sample art, visually inspected | Not used; not a player/platform asset |
| `Assets/DragonEx_Free/other/effect10.png` | 2953 x 2362 px | Effect artwork by folder and name | Not used |
| `Assets/DragonEx_Free/TextMesh Pro/Sprites/EmojiOne.png` | 512 x 512 px | TMP emoji atlas | Not used |
| `Assets/Welcome/2d-template.png` | 1400 x 400 px | Unity template banner art | Not used |

## Visual fallback note

Yellow1 is the selected player. `PlayerPlaceholder.png`, `CloudPlaceholder.png` and `Walk_Placeholder.anim` remain as earlier generated assets, but the updated builder no longer assigns them to the player or cloud platforms. The cloud pack models remain 3D visuals; the gameplay surfaces use real 2D BoxCollider2D components.

## Current scene verification

- Latest Unity 6 Editor GUI build from a saved `SampleScene` reported success and saved `Assets/Scenes/GameScene.unity` and `Assets/Scenes/ClearScene.unity` at 2026-12-27 00:39 local project time. A separate Batch Mode attempt was blocked by the Licensing Client IPC connection; the Editor GUI build completed successfully.
- Build Profiles > Scene List shows enabled `GameScene` at index 0 and `ClearScene` at index 1. No separate platform-specific Build Profile asset exists yet.
- GameScene uses the selected `Yellow1.prefab`, the baked Clouds_v07_02 silhouette, a single `SingleFlag.png` Sprite, and 12 steps rising about 1.68 world units each. Cloud artwork was reduced from roughly 4.36 x 2.4 to close to 3.43 x 1.06 world units per step. `CloudTowerLayout` randomizes the existing step transforms each time GameScene starts; it uses the player's speed, jump impulse, Rigidbody2D gravity, world-space CircleCollider2D radius, platform widths, vertical gaps and fixed camera bounds to constrain successive positions. It checks adjacent SpriteRenderer world bounds for at least 0.25 units of clear space and requires at least 1.1 units of horizontal center stagger. The camera is Y-follow only and no AudioListener is added. Every platform has a solid BoxCollider2D; the flag has a reduced trigger collider sized to the single flag.
- `PlayerController` uses move speed 6, jump impulse 11, and gravity scale 3. The ideal vertical rise from these values is about 2.06 world units before collider and landing clearance, and maximum adjacent platform center offset is 2.6 units.
- In Play Mode, GameScene started visibly with Yellow1 at the lower starting platform, and the cloud art was visibly white/near-white. The refreshed GUI build showed visibly smaller cloud sprites with clear gaps. Three Play Mode starts in this spacing pass produced distinct random seeds and position sets (visible in Console `CLOUD_LAYOUT` logs). The latest run's Console showed 0 warnings and 0 errors. The Pixel Skies layers added sky, distant cloud banks and nearer cloud forms; tile boundaries/broad horizontal changes remain visible in the current background composition.
- ClearScene visibly shows its congratulations message and replay button. Clicking the button in Play Mode returned to GameScene.
- Play Mode keyboard injection from this Windows automation session did not register A/D; the player did not move after repeated attempts. Space also showed no verified movement. Therefore crossing even a few platforms, facing while moving, jumping, full climbing, flag-trigger entry from multiple directions, and the trigger's rejection of distant/platform-only contact remain untested. Three randomized layouts were observed in this spacing pass, but reachability has not been confirmed by actual jumping. The ClearScene replay-button return was tested in an earlier GUI session.
