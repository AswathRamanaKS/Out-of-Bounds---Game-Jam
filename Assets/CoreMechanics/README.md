# Core Mechanics kit (Spider Game)

Reusable spider traversal + fly / web-trap mechanics for the jam. No dependency on the RoofGame code,
on scene names or on any particular scene. Everything below was built and tested in Unity 6000.3.2f1,
Built-in render pipeline, legacy Input Manager.

## What's in it

| Folder | Contents |
|---|---|
| `Assets/TraversalLab/Scripts` | Spider controller: `SpiderTraversal` (walk/climb any surface, jump, web zip/swing/rappel), `SurfaceGait` (8-leg stepping on `SpiderLegIK`), `WebAim`, `TraversalCamera`, `TraversalLab` (input host, pause, reset), `TraversalInput` |
| `Assets/CoreMechanics/Scripts` | `FlyAgent`, `FlightVolume`, `FlyAttractor`, `FlyThreat`, `WebTrap`, `WebHarvester`, `FlySpawner` |
| `Assets/CoreMechanics/Prefabs` | `SpiderPlayer` (rig + controller + camera + input + harvester + threat, all references inside), `Fly_PROXY` (**placeholder art**), `WebTrap` |
| `Assets/CoreMechanics/Scenes/MechanicsLab_Demo.unity` | Demo: flies, lamp attractor, perch crate, 3 webs, spawner, player |
| `Assets/CoreMechanics/Editor` | `Core Mechanics/1 Build prefabs and demo scene`, `Core Mechanics/2 Run tests` |

## Importing into another project

`Exports/SpiderCoreMechanics_2026-11-28.unitypackage` (49 entries) contains `Assets/CoreMechanics`, `Assets/TraversalLab`,
`Assets/Script/SpiderLegIK.cs` and the spider model `Assets/Assets/voided_spider.glb`.
The target project needs: Unity 6, Built-in pipeline, legacy Input Manager (Horizontal/Vertical/Mouse X/Mouse Y axes),
and the **glTFast** package (`com.unity.cloud.gltfast`) to import the .glb. Then open `MechanicsLab_Demo` or drop
`SpiderPlayer` into a scene. (The traversal lab scene and its tests are not in the package: the lab scene still carries
the original project's disabled controllers; `Traversal Lab/2 Run acceptance tests` only works in this project.)

## Controls (SpiderPlayer)

| Input | Action |
|---|---|
| Mouse | look / steer (legs lead sharp turns) |
| WASD | move; on a rappel line W/S reel up/down |
| Shift / Ctrl or C | sprint / low crawl (crawling also lets you get closer to flies) |
| Space | jump; on a line: let go |
| RMB | aim (over-the-shoulder, anchors snap) |
| LMB tap / hold | zip to the target / swing from it |
| E | rappel (on a wall, ceiling, or at a ledge edge); again to let go |
| **F (hold)** | wrap a trapped fly within reach (2 m) and in clear line of sight. Deliberately not E, so it can never start a rappel. A fresh unbroken 0.8 s hold on the same capture is needed: releasing, a change of target, losing reach or sight, or disabling resets it |
| **B** | build a net: toggle build mode (see below) |
| Esc / click | Esc cancels build mode first; otherwise pause / resume (click) · R reset to where the prefab was placed (also cancels building and removes player nets) |

## Building nets (WebBuilder, on the SpiderPlayer)

B enters build mode; you keep walking and looking. Aim the view centre at a solid surface:
**LMB** places a point, **RMB** takes back the last one, **B / Esc** cancels. The third valid point finishes the net.
While building, mouse buttons never reach the spider (no zip/swing/aim), and after the finishing click they stay
blocked until LMB is released, so one click can never both place a point and fire a line. A live preview (points,
strands, closing strand) and the reason a spot is refused are shown on screen.

A point is refused when: nothing solid is under the reticle; it is beyond `reach` (7 m) of the spider or the spider
can't see it; a strand would be shorter than `minSpan` (0.8 m) or longer than `maxSpan` (6 m); the triangle is under
`minArea` (0.6 m², i.e. three points nearly in a line); anything crosses an edge or the inside of the triangle (a fan of
test lines covers the whole inside, not just the centre); or the net would lie flat against a surface.
Placed points are re-checked every frame and on the final click: if the object a point sits on is disabled, destroyed
or moved (> 2 cm), that point and later ones are dropped; on the final click all points must still be in reach.

The finished net (`SpiderNet` + a triangle-shaped `WebTrap`) is woven in over `weaveTime` (0.6 s) and catches nothing
until it is done; the catching area is exactly the visible triangle. It uses the normal web lifecycle (capacity
`netCapacity` 3, `netEscapeTime` 12 s, hold-F harvest, optional `netScope`). Its corners stay attached to the objects they
were placed on: if those all move together (a moving platform) the net follows; if one moves on its own (a strand would
stretch or sag > 5 cm) or a support is disabled/destroyed, the net **breaks**: its flies break free (FlyEscaped) and it
is removed. At most `maxWebs` (4) nets exist; a new one removes the oldest. `ClearWebs()` removes them all.
No silk cost yet (add one in WebBuilder.Finish if the game needs it). Events: `WebCreated(net)`, `net.Broken(net)`.
Demo: the "Net corner" (three posts and a beam, left of the start) is set up for building nets.

## Drop the player into a new scene

1. Drag `SpiderPlayer.prefab` into the scene and delete the scene's default Main Camera (the prefab has its own).
2. Ground and walls: any colliders on layers other than 2 (Ignore Raycast). The spider and flies live on layer 2.
3. Press Play. Click once to capture the mouse.

## Add flies and webs

1. Add an empty with **FlightVolume** and size it to the air space flies may use.
2. Add **FlySpawner**: set `flyPrefab` (Fly_PROXY or your fly), `volume`, `poolSize` (made up front, never more), `maxActive`, `spawnInterval`.
3. Optional **FlyAttractor**s: `weight` = how much flies favour it; tick `perch` for a landing zone (flies land on colliders inside it).
4. Place **WebTrap** prefabs. The web is the rectangle `size` in the trap's local X/Y plane (faces local Z).
   `capacity` = flies held at once, `escapeTime` = seconds before a trapped fly breaks free (0 = never).
5. The player prefab already has **FlyThreat** (flies flee from it; scare radius grows with speed, shrinks while crawling)
   and **WebHarvester** (hold F).

## Webs and scopes

- A fly tests the path it actually flew each frame (after obstacles) against every web; the **first web along the path**
  that can take it catches it (full, out-of-scope or just-escaped webs are skipped). Creation order never matters, a
  wall in front of a web stops the fly first, and fast flies (tested at 60 m/s with 0.1 s frames) are still caught.
  Standing on, sliding along, or leaving the web plane is never a catch; flying in and stopping on it is.
- A caught fly stays at the spot it hit **relative to the web**: move or turn the web and the fly goes with it
  (its visual only struggles in place, within `struggleAngle`).
- **Scope:** `FlyAttractor.scope`, `FlyThreat.scope` and `WebTrap.scope` can be set to a FlightVolume; then they only
  affect flies whose `volume` is that one. Left empty (the default) they affect every fly. Use this for separate rooms.

## Events (no score is built in — listen and score however the game wants)

```csharp
trap.FlyCaught    += (trap, fly) => { };   // once per catch
trap.FlyEscaped   += (trap, fly) => { };   // escape timer, or the web was disabled/destroyed
trap.FlyHarvested += (trap, fly) => { };   // the player wrapped it
harvester.Harvested += fly => { };          // same moment, from the player's side
fly.Trapped / fly.Escaped / fly.Harvested / fly.Despawned   // per fly; fire once per life
spawner.Spawned += fly => { };
```
Identity: `fly.Life` counts lives (a life runs from Spawn until Despawn / disable / destroy); `fly.Capture` counts
captures. **Per capture:** Trapped/FlyCaught once, then Escaped/FlyEscaped *or* Harvested/FlyHarvested once (or nothing if
the fly is despawned or destroyed while caught). A fly that escapes can be caught again in the same life (a new capture).
**Per life:** Harvested at most once (it ends the life), Despawned exactly once. Disabling a caught fly ends its life and
frees the web; enabling it again starts a clean new life. Listeners are never cleared, so pooled flies keep them.
`Spawn` refuses (returns false, fly stays inactive) if there is no free spot, and assigns the new volume before placing.

Useful calls: `spawner.ResetAll()`, `trap.ReleaseAll()`, `fly.Despawn()`, `fly.FlyScripted(velocity)` / `StopScripted()`
(straight-line flight for cutscenes/tests; obstacles and webs still apply).

## Main parameters

- `FlyAgent`: `cruiseSpeed` 2.2, `fleeSpeed` 6.5, `acceleration` 10, `turnRate` 300°/s, `wanderInterval` 1.6 s,
  `jitter` 0.6, `lookAhead` 1.2 m, `bodyRadius` 0.08, `perchChance` 0.35, `perchTime` 2–5 s, `recoverTime` 1.2 s,
  visual: `visual` (banks into turns), `leftWing`/`rightWing` (flap), `flapRate`, `flapAngle`, `maxBank`.
- `FlyThreat`: `stillRadius` 2.2, `fastRadius` 8 at `fastSpeed` 4.8 m/s, `crawlFactor` 0.6.
- `WebHarvester`: `reach` 2 m, `holdTime` 0.8 s, `showPrompt`.

## Fly art: Fly_PROXY is a placeholder

`Fly_PROXY` is three spheres and two quads — it is not final art. Wanted final asset (FBX):
- ~0.15 m long in Unity units at scale 1, +Z forward, +Y up, pivot at the body centre.
- Separate wing bones or meshes `Wing_L` / `Wing_R` hinged at the wing root, flapping about local Z
  (or a looping flap animation clip + an idle "perched" clip with folded wings).
- Optional: legs folded for flight, a struggle clip for when trapped, a cocoon/wrapped mesh (~0.12 m).
- ≤ 1.5k triangles, one material, 256–512 px texture.
To swap: duplicate Fly_PROXY, replace the children of `Visual`, re-assign `leftWing` / `rightWing`.

## Tests

`Core Mechanics/2 Run tests` runs in a new empty scene and writes `Logs/CoreMechanics-tests.txt`:
no scene dependencies; flight volume & obstacle clearance; calm → flee → recover and speed-scaled fear; perch & takeoff;
capture at 25 and 60 m/s plus near misses; capacity; hold-F harvest exactly once (early release, held key, out of reach);
escape timer; disabling/destroying webs and flies; pooling lifecycle and reset; SpiderPlayer prefab in a fresh scene;
zero errors/exceptions per scenario. Traversal tests: `Traversal Lab/2 Run acceptance tests` (in the lab scene).

Known limits: all input in tests is scripted (real keyboard/mouse feel not machine-verified); the traversal camera still
has the framing/comfort failures listed in `Logs/Traversal-progress.md`.
