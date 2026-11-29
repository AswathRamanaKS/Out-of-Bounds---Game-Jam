# Garden creatures (UOR)

Source: Art/Creatures/creatures_UOR.blend (restyled working file)
Original downloads kept untouched in Art/Creatures/creatures_source_import.blend

All FBX use the same units as Assets/Art/House/UOR_House.fbx (1 unit = 1 m of house scale).
All creatures face -Y in Blender (+Z in Unity). Animations are in-place (no root motion).
Unity import: Rig = Generic, tick "Bake Axis Conversion", set loop on the loop clips.
Textures are flat colour; set Mantis_Palette.png to Filter Mode = Point.
Robin feathers need an alpha-cutout material (alpha is in Robin_Flat.png).

| Creature | Size | Bones | Clips (loop = L) |
|---|---|---|---|
| Gecko.fbx | 0.30 m long | 53 | Idle L, Walk L, Run L, Lunge, Alert, Webbed L |
| Mantis.fbx (original model) | 0.32 m long, 0.18 m tall | 28 | Idle L, Walk L, Strike, Threat, Webbed L, Hit |
| Robin.fbx (window guard) | 0.29 m long | 609 | land_idle_A0/A1/A2 L, idle_turnL/R, hop_start/1/end, fly_start, air_fly_A0/A1/A2 L, fly_revolve L, fly_end, Peck, Threat, static_pose |
| OrangeBird.fbx (ground hopper) | 0.18 m tall | 42 | Idle L, Hop L, Peck, LookAround, Alert, FlyAway |

Foot-matched move speeds: Gecko Walk ~0.07 m/s, Run ~0.26 m/s.
Mantis Walk, OrangeBird Hop: tune move speed by eye (~0.04 m/s, ~0.05 m per hop).

Bones useful for code: Gecko head.001, Mantis head / tibia.L / tibia.R (grab point),
Robin Head / Head.Lowerpeck, OrangeBird Head_M.
