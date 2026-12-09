# Procedural humans (the hero on one continuous skin)

Guidance for rebuilding the hero (`art/monsters/valkyrie.json`, now the box `humanoid` plan) the
way `beast` builds animals: one `Skin` field, decimated, soft-skinned from the numpy field, albedo
baked, `eye_part()` eyes. Read `procedural-creatures.md` first; its rules (one field, `CHAIN_STEP`,
`Skin.reach`, `paint` weights, review sheets) all still apply. Source keys are listed at the end.
**[unverified]** marks a rule I could not check against a primary source; **[derived]** marks
starting numbers I worked out from the sourced landmarks, to be tuned by the review loop.

## 1. Proportions in head units

Work in `h` = total height / heads. The current valkyrie is 0.9 tall with a 0.2 head: 4.5 heads,
a chibi. Put `height` and `heads` in the JSON and derive everything else from `h`.

- Normal adult: 7.5 heads; Loomis's ideal: 8; fashion: 8.5; heroic: 9. He calls 7.5 "dumpy" [LF].
  The half head a normal person lacks is mostly leg: "raise the crotch to the middle of the figure"
  to idealise [LF]. Hero: 7.5-8 (8 is Loomis's female ideal) [LF].
- Landmarks for 8 heads, measured from the floor [LF, p. 26-27]: crown 8, chin 7, shoulders 1/6 of
  the way down (about 6.7), nipples about 6, crotch 4 (the middle), knees "just above the lower
  quarter" (about 2.1), heel 0. A hanging arm's wrist is level with the crotch. The male elbow is
  level with the navel. The female elbow is above the navel.
- Widths [LF]: the male figure is 2⅓ heads wide. The female is 2 heads at the widest point, and
  her waist is 1 head across. The male waist is a little over 1 head, and his nipples are 1 head
  apart. In front, a woman's thighs are slightly wider than her armpits.
- Female vs male [LF, female mannikin]:
  - Female: a smaller ribcage, a wider and deeper pelvis, narrower shoulders. The hip bones come
    up to the navel line; in a man they are 2-3 inches below. The waistline is above the navel
    (a man's is just below it).
  - Female forms: the great trochanter juts further out; the buttocks are fuller, rounder and lower;
    the thighs are flatter and wider; the calf is smaller; wrists and ankles are smaller. Muscles
    are "less prominent, more straplike", except the thighs and buttocks. The average woman has
    shorter legs and heavier thighs than the ideal.
- Stylised but believable at our camera (top-down-ish 3/4, hero about 0.9 units tall): keep the
  sourced landmarks and widths, and exaggerate only what reads from above: shoulders and helmet,
  hands and weapon, head size. A head at 7-7.5 heads (instead of 8) keeps the face readable from
  above [unverified, a judgement call; check it in game captures]. TF2 designed its proportions
  for silhouette and left out high-frequency detail [TF2].

## 2. The body as overlapping volumes (maps onto `Skin.ball` / `Skin.chain`)

Prior art: Shen and Thalmann's "Body Builder" built bones, muscle and fat from ellipsoids and
ellipsoidal metaballs. Wilhelms built each muscle from 3 ellipsoids: a tendon, the belly, a
tendon. Scheepers made muscle bellies ellipsoids that scale with the pose [NT, related work].
Aubel and Thalmann found that ellipsoids give an unrealistic armpit crease where several joints
meet (the shoulder) [AT, from a search excerpt only].

Forms to aim for, from artist anatomy:
- Ribcage: an egg, with a boxy bottom showing a front and a side plane [PM].
- Pelvis: a box with rounded edges [PM].
- Thigh: a cylinder tapering to a boxy knee [PM].
- Forearm: a "chicken drumstick", thick and meaty in the top half, bone and tendon below. It is
  round at the top and becomes a box at the wrist; the wrist is narrower [PF].
- Calf: an upside-down bowling pin. It slants high on the outside and low and heavy on the inside,
  and the medial head is the bigger one. The Achilles tendon is narrowest about 3 fingers above
  the heel [PC].
- Deltoid: a pyramid, not a sphere ("bubblemen"). It inserts halfway down the humerus, a little
  towards the front. The trapezius attaches to the top plane of the shoulder, the deltoid to the
  bottom plane, so the deltoid cups the shoulder joint [PD].

Starting elements for the female hero (centre heights from the floor, half-sizes, all in `h`;
-y is the front, as in `beast`) [derived]:

| Element | Centre (x, y, z) | Half-size / radius | Notes |
|---|---|---|---|
| ribcage | 0, 0, 6.0 | 0.72, 0.55, 0.8 | ellipsoid, top tilted back a little |
| waist | 0, 0, 5.15 | 0.5, 0.42, 0.35 | the 1-head waist; the narrowest part from the front |
| pelvis | 0, 0.05, 4.55 | 0.8, 0.55, 0.45 | as wide as the armpits or a bit wider |
| glutes | ±0.38, 0.35, 4.25 | r 0.38 | fuller and lower on a woman |
| bust | ±0.42, -0.4, 5.95 | r 0.28 | small under mail |
| neck | chain 0,0.05,6.6 → 0,-0.02,7.05 | r 0.3 → 0.26 | rises forward a little |
| trapezius | chain 0,0.12,6.95 → ±0.8,0.05,6.7 | 0.3 → 0.14 | slope, not a shelf |
| deltoid | ±0.88, -0.03, 6.45 | 0.24, 0.26, 0.38 | pyramid: reach halfway down the upper arm |
| upper arm | chain shoulder 6.6 → elbow 5.1 | 0.24 → 0.17 | biceps ball at the front, triceps behind, upper half |
| forearm | chain elbow → wrist 4.0 | 0.21 (top third) → 0.12 | wrist scale (1.4, 1, 1): a box |
| thigh | chain hip (±0.45, 4.3) → knee 2.1 | 0.43 → 0.24 | knees closer in than the hips |
| knee | ±0.33, -0.05, 2.1 | r 0.22 | a boxy cap ball |
| calf | ±0.33, 0.1, 1.6 | 0.24, 0.27, 0.45 | inner head lower and bigger |
| shin to ankle | chain knee → ankle 0.3 | 0.2 → 0.12 | |

How it fails, and the fixes:
- **Sausage limbs:** every segment the same thickness, the same on both sides. Taper each chain.
  Put the bellies high (the forearm and the calf) and keep the joints bony and narrower. Give each
  limb an asymmetric profile: the deltoid bump on the outside, the medial calf low [PD, PF, PC].
- **Mannequin:** a box torso and no waist. Use separate ribcage and pelvis volumes joined by a
  narrower waist. Check the front view for the 1-head waist and the side view for the back curve
  (ribcage back, glutes out) [LF, PM].
- **Bubblemen / balls stuck together:** round deltoids, round biceps. Use ellipsoids (`scale=`)
  set along the limb axis, and blend them as one field (see `procedural-creatures.md`) [PD].
- **Webbing:** the field blends anything close. Arms modelled hanging fuse to the ribs, and inner
  thighs fuse at the knees. Build in an A-pose (arms about 40-45° from vertical, a hand's width
  between the knees), and use a negative ball in the armpit if it still webs [unverified,
  pipeline reasoning]. The idle and walk loops then need a constant arm-down offset, because
  today the rest pose is the displayed pose.

## 3. Head and face

- Loomis's head is a ball with the sides sliced off. The brow line is the equator. The face
  divides into 3 equal parts: hairline to brow, brow to nose base, nose base to chin. The jaw
  attaches halfway round the ball. The ears sit between the brow line and the nose line. The
  eyes and cheekbones are below the brow line [LH, plates 1-3].
- The front view fits a box 3 units wide by 3.5 tall, the side view a 3.5 x 3.5 square: the head
  is about as deep as it is tall. The eye line is halfway between the crown and the chin [LH].
  An eye is about 1/5 of the face width, with one eye width between the eyes [PL, from a search
  snippet].
- Feminine reads as smooth and round; masculine as square and angular. A woman's mouth and nose
  are more delicate [LH].
- The mouth wraps round the curve of the teeth ("muzzle"), not flat on the face. The lids close
  over the eyeball like lips over a curved surface [LH].
- The eyeball is about 24 mm across [EYE, search snippet], about 1/9-1/10 of the head's height.
- In the pipeline [derived]:
  - Skull: one ellipsoid.
  - Jaw and chin: a chain under the front, ending in a small chin ball.
  - Cheekbones: two flat balls below the eye line.
  - Nose: a short chain that tapers out from the brow, with a tip ball.
  - Brow: a soft ridge.
  - Eyes: use the cat's method, not a socket carved with a negative ball. Set the eyeball behind
    the skin with `Skin.reach` so the lids cut the outline. `eye_style.iris` about 0.5 (white
    shows), a round pupil.
  - Mouth: paint it (a darker lip colour in the bake), don't carve it.
  - Ears: flat chains, `scale` thin, `paint` raised (see the creature lessons).
- Uncanny: Mori advises aiming for the first peak, "a moderate degree of human likeness". A
  mismatch reads as eerie (a hand that looked real and isn't), and movement makes it worse
  [MORI]. So keep the face simple and consistent: plain painted eyes and a painted mouth, no
  realistic skin texture on a toy-like head, no blinking or jaw rig.
- What reads at game distance: the head is likely 10-20 px on screen [unverified estimate; measure
  a capture]. Only the brow shadow, the eye spots, the nose ridge, the hair mass and the helmet
  survive. Check every face change at the in-game size, not only in `--zoom 4` close-ups.
- Hair: the cap can be part of the field with its own `paint` material, so it moves with the
  head. Make braids separate tube meshes (`_tube`) of alternating offset lobes, weighted from
  `head` at the root to `chest` lower down, so they don't stretch the scalp. Godot's
  `SpringBoneSimulator3D` can wiggle a hair or cloth bone chain [GSB]. Skip it at first [layout
  unverified].

## 4. Hands and feet on a low budget

- Hand length about equals the face, chin to hairline (about 0.85 of the head). Women's hands are
  smaller and more delicate [LH].
- At game size, spend nothing on separate fingers. Use a mitten with a separate thumb lobe. The
  hero holds a weapon, so model a closed grip: the palm ball, a finger roll curled round the hilt,
  and the thumb over it [unverified practice]. The creature lessons already found that toes don't
  read. Mori's eerie prosthetic hand argues against half-real hands [MORI].
- Polycount names the areas that need geometry for deformation: crotch/hips/butt,
  shoulders/armpits, mouth corners/cheeks, knees, elbows, hands/fingers. Put no polygons where
  they don't add to the silhouette [PCT].
- Decimation can't follow edge loops. Instead, give `Decimate` a vertex group (shoulders, elbows,
  knees, hips, face) and its factor, and turn on Symmetry (X) so the halves match [BDEC].
- Feet: boots as a wedge with a heel and a toe ball; no toes.

## 5. Clothing and armour over the body

Choose a method per garment:
1. **In the field (tight clothes):** mail shirt, trousers, boots and wristbands are body elements
   with their own `mat`. They deform exactly with the skin. The bake can add detail such as the
   mail texture. This is the cheapest and most robust method [derived].
2. **Shell (loose but body-shaped):** a tunic hem, a skirt. Build a second `Skin` from the same
   elements with radii grown by the thickness, clipped to the region. Or use Blender's
   Shrinkwrap with an offset (snap mode "Outside Surface") [BSW], or Solidify (whose thickness
   depends on unapplied object scale) [BSOL]. Skin the shell with the **body's** element field:
   `Skin.field` takes any points, so give the shell's vertices the body's weights and it follows
   like the skin [derived]. Blender's equivalent is the Data Transfer modifier, which copies
   weights from the nearest source elements [BDT].
3. **Rigid pieces:** the helmet with its wings, pauldrons, belt buckle, bracers. One bone each,
   weight 1 (`_obj(name, bone, ...)`, as today). Helmet and wings go to `head`. A pauldron goes
   to the upper arm, not the chest, or it clips when the arm lifts [unverified practice].
- Skirt: weight it to the pelvis, blending to both thighs. MakeHuman fits skirts and gowns to a
  dedicated "helper-skirt" geometry, not to the legs [MPFB-BM]. With leg-only weights the skirt
  tears between the legs in the walk [unverified].
- Cloak: from the shoulders, weighted `chest` at the top fading to `body`, never to the legs.
  Keep it a small gap off the back and the calves. For motion, add 2-3 cloak bones that lag
  behind in the clip, or use `SpringBoneSimulator3D` [GSB] [unverified layout].
- Thickness at game distance: a shell 0.03-0.06 h off the skin. Thinner and the skin pokes through
  under linear skinning; thicker and it reads as a puffy suit [unverified, tune by review].

## 6. Rigging and deformation

- Joint position: put each joint at the centre of the limb's cross-section, not on the surface.
  MakeHuman's base mesh carries "joint cubes" at bone heads and tails: "a bone ... will stretch
  from exactly the knee joint cube to the ankle joint cube". Their rigs also place joints at the
  mean of a ring of skin vertices [MPFB-BM, MPFB-RIG]. Our skin elements know their joint
  points: use the chain's joint point, not a hand-picked offset.
- Bones: MPFB's `game_engine` rig (Unreal-style names) has 53 bones, 30 of them fingers. Without
  fingers it has 23: root, pelvis, spine_01-03, neck_01, head, and per side clavicle, upperarm,
  lowerarm, hand, thigh, calf, foot, ball [MPFB-RIG].
- Our minimum [derived]: keep today's names so the clips in `LOOP_ANIMS` / `ONESHOT_ANIMS` still
  work. `body` = pelvis/root, `chest`, `head`, `arm_*` = upper arm, `leg_*` = thigh. Add children
  `forearm_*`, `hand_*`, `shin_*`, `foot_*`, and optionally `neck` and `clavicle_*`, plus 2-3
  cloak bones. Without elbows and knees the walk swings stiff sticks.
- The arm rising above the shoulder is better done with a clavicle bone than with shoulder
  rotation alone [PCS]. Bind pose (A vs T) is debated on Polycount [PCS]. Use an A-pose anyway
  to stop the field webbing (section 2).
- Godot gets linear blend skinning (LBS). glTF defines skinning as a weighted linear sum of joint
  matrices [GLTF]. LBS blends the matrices into a non-rigid transform: the "candy-wrapper" skin
  collapse under twist, and loss of volume at bent joints [KAV].
- Blender's Armature "Preserve Volume" (dual quaternion) hides this in Blender renders, but the
  glTF export doesn't carry it [BARM, GLTF]. Render review poses with it **off**. Corrective Smooth
  only fixes distortion inside Blender [BCS]. Bendy bones (B-bones) are Bézier segments [BBB] and
  don't exist in glTF [unverified, not in the spec's skin model].
- Fixes that survive export:
  - Limit the forearm's twist in the clips; or add a `forearm_twist` bone at mid-forearm that
    takes half the wrist roll.
  - Keep each element's weights to its own segment. Blend only across the joint with
    `bones_end`, over about 15-25% of each neighbour, so a joint bends rather than turning to
    rubber.
  - Put a small extra ball on the outside of the elbow and knee (the bony point), weighted to the
    upper bone, so a bent joint keeps its corner [derived].
- Influences: the glTF exporter writes 4 joint influences per vertex by default. Other counts
  than 4 or 8 "may appear incorrectly in many viewers" [BGLTF]. Godot can use 8
  (`ARRAY_FLAG_USE_8_BONE_WEIGHTS`) [GMESH]. `_skin` keeps every weight above 0.02, so cap it to
  the top 4 and renormalise before export, or the exporter drops weights silently [derived].

## 7. Review checklist

Render with `blender -b -P .../build.py -- valkyrie sheet --tag <round>`, then:
1. **Orthographic front and side against a head-unit grid** (new view to add: `cam.data.type =
   "ORTHO"`, 9 horizontal lines at k·h). Check the chin at 7, nipples about 6, navel about 5,
   crotch 4, knee about 2.1, the wrist at the crotch, the elbow at or above the navel, shoulders
   2 h wide, waist 1 h, the eye line at half the head [LF, LH]. The current sheet is a 50 mm
   perspective camera, so its proportions are only approximate.
2. **Reference overlay:** MPFB's base mesh and assets are CC0 [MPFB-LIC]. Render a default
   female at the same height as a grey ghost behind the hero in the ortho views, and compare
   silhouettes [derived].
3. **Silhouette only:** flat black at the in-game size and pitch. TF2 validated its characters by
   their silhouettes alone [TF2]. Helmet wings, braids, cloak and weapon should separate from the
   body mass.
4. **Game camera at native pixels:** judge the face, the hands and the shoulders there, not in
   close-ups (art-direction.md, "Evaluate at three distances").
5. **Deformation poses (Preserve Volume off):**
   - walk frames at the extremes (thigh ±30°, knee 60°)
   - attack (arm forward 90°, elbow 90°)
   - arm raised above the shoulder
   - forearm twisted 90°
   Look for candy-wrapper, collapsing elbows and knees, armour clipping, and the skirt tearing.
6. **Face close-up:** `still --zoom 4 --head --yaw 20 --pitch 10`. Check the eye depth under the
   brow, that the pupils are centred, and that there's no "blob" (a missing jaw or chin plane).
   Compare with a photo from the same angle.
7. **Counts:** triangles near the `tris` budget (start at about 20k for the hero); at most 4
   influences per vertex; the eye texture present in Godot.

## Sources

- [LF] Loomis, *Figure Drawing for All It's Worth* (1943), pp. 26-28, the female mannikin. OCR:
  https://archive.org/download/livros-andrew-loomis/1943%20-%20Figure%20Drawing%20For%20All%20It%27s%20Worth%20-%20Andrew%20Loomis_djvu.txt
- [LH] Loomis, *Drawing the Head and Hands* (1956), plates 1-3, women's heads, hands:
  https://archive.org/download/livros-andrew-loomis/1956%20-%20Drawing%20The%20Head%20And%20Hands%20-%20Andrew%20Loomis_djvu.txt
- [PD] Proko, deltoids: https://proko.com/course-lesson/how-to-draw-deltoids-anatomy-for-artists/notes
- [PF] Proko, forearms: https://www.proko.com/course-lesson/how-to-draw-forearms-anatomy-for-artists/notes
- [PC] Proko, calf: https://proko.com/course-lesson/how-to-draw-the-calf-anatomy-for-artists/notes
- [PM] Proko, mannequinization: https://www.proko.com/mannequinization-structure-of-the-human-body
- [PL] Proko, Loomis front view (search snippet only):
  https://proko.com/course-lesson/loomis-method-front-view-real-time-demo
- [NT] Nedel & Thalmann, Real Time Muscle Deformations Using Mass-Spring Systems, related work
  (Shen, Wilhelms, Scheepers): https://www.cs.upc.edu/~pere/PapersWeb/SGI/Thalmann.pdf
- [AT] Aubel & Thalmann 2000 (blocked; search excerpt only):
  https://infoscience.epfl.ch/record/101095/files/Aubel_Thalmann_CAS_00.pdf
- [EYE] Eyeball diameter, BioNumbers (search snippet): https://bionumbers.hms.harvard.edu/bionumber.aspx?id=109680
- [MORI] Mori, The Uncanny Valley (IEEE Spectrum translation): https://spectrum.ieee.org/the-uncanny-valley
- [TF2] Mitchell, Francke, Eng, Illustrative Rendering in Team Fortress 2 (NPAR 2007):
  https://steamcdn-a.akamaihd.net/apps/valve/2007/NPAR07_IllustrativeRenderingInTeamFortress2.pdf
- [KAV] Kavan et al., Skinning with Dual Quaternions: https://users.cs.utah.edu/~ladislav/kavan07skinning/kavan07skinning.pdf
- [GLTF] glTF 2.0 spec, skins / JOINTS_n: https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html
- [BGLTF] Blender glTF exporter, Skinning: https://docs.blender.org/manual/en/latest/addons/scene_gltf2.html
- [BARM] https://docs.blender.org/manual/en/latest/modeling/modifiers/deform/armature.html
- [BCS] https://docs.blender.org/manual/en/latest/modeling/modifiers/deform/corrective_smooth.html
- [BBB] https://docs.blender.org/manual/en/latest/animation/armatures/bones/properties/bendy_bones.html
- [BSW] https://docs.blender.org/manual/en/latest/modeling/modifiers/deform/shrinkwrap.html
- [BSOL] https://docs.blender.org/manual/en/latest/modeling/modifiers/generate/solidify.html
- [BDT] https://docs.blender.org/manual/en/latest/modeling/modifiers/modify/data_transfer.html
- [BDEC] https://docs.blender.org/manual/en/latest/modeling/modifiers/generate/decimate.html
- [GMESH] Godot Mesh, 8 bone weights: https://docs.godotengine.org/en/stable/classes/class_mesh.html
- [GSB] Godot SpringBoneSimulator3D: https://docs.godotengine.org/en/stable/classes/class_springbonesimulator3d.html
- [MPFB-RIG] https://github.com/makehumancommunity/mpfb2/blob/master/src/mpfb/data/rigs/standard/rig.game_engine.json
- [MPFB-BM] https://static.makehumancommunity.org/mpfb/docs/assets/concept_basemesh_and_helpers.html
- [MPFB-LIC] https://github.com/makehumancommunity/mpfb2/blob/master/LICENSE.ASSETS.md
- [PCT] http://wiki.polycount.com/wiki/Topology · [PCS] http://wiki.polycount.com/wiki/ShoulderTopology

## Lessons from building the valkyrie (plan "human", 2026-12-09)

- **Units:** `h` = height / heads for the head, `b` = h·(heads−1)/7 for the body: the 8-head
  landmark table (section 2) squeezed below the chin, so the table's numbers work unchanged at
  7.5 heads. `head_scale` grows only the head.
- **Game camera:** the hero is about 30 px tall at the play camera (FollowCamera offset (0, 13, 6),
  50° fov, 900 px high); the head is about 8 px. Render `-- <id> game` (native pixels ×3) every
  round. Faces barely read there; the helm, braids, skirt colour and cloak do.
- **Review renders without the walk:** with no `--action`, renders now use the rest pose
  (`pose_position = REST`). Before that, the stacked NLA tracks showed walk frame 0.
- `--bare` skips skirt, cloak, helm and braids, to review the body and face.
- `ortho` draws red lines at k·b and a white line at the crown. Chin, nipples, navel, crotch, knee
  and wrist-at-crotch were all checked against it.
- **Arms at 12° from vertical** don't web onto the ribs (no negative armpit ball was needed), and
  the clips need no arm-down offset.
- **Eyes:** iris 0.5 with a small lid ball reads as staring. Use iris 0.6, eye 1.5×, the lens sunk
  only 0.15 er, and a wide flat upper-lid ellipsoid (1.12 × 0.45 × 0.34 er, at 0.5 er above the
  eye's surface point), which covers the top of the iris.
- **Brow:** a brow ellipsoid 0.07 hd deep, standing proud of the eyes, reads as a Neanderthal
  shelf. Set it back to y −0.31 hd and 0.05 hd high.
- **Neck material:** mail from the trapezius bleeds up the neck. Give the neck chain `paint` 3.
- **Shells:** skirt and cloak rings use `_outer()` (march in from outside). The plain `reach()`
  returns 0 between the legs. Leave the arm elements out of the field, or the skirt balloons
  over the hands. Make each ring's radius never smaller than the ring above, so the cloth hangs.
- **Skirt weights:** body → legs reaching 0.92 at the hem, split by x. At 0.75 the swinging thigh
  poked through a short skirt.
- **Cloak:** chest at the top fading to its own `cloak` bone (from 5.2 b down). The walk holds it
  14° back; without that the back leg passes through it.
- **Knees:** `rot x` positive bends the knee backward (foot back) on these down-pointing bones.
  `shin_*` take a 22° offset ± 22°, at a quarter phase from the leg swing.
- `_skin` caps weights to the strongest 4 and renormalises; the exporter would drop the rest.
- **Godot import:** textured GLBs need `gltf/embedded_image_handling=3` (see creatures doc).

## More humans on the plan (elves, watch, shopkeeper, zombies; 2026-12-09)

- Optional parts follow the colours: no `helmet` colour = no helm (a hair cap covers the crown,
  `Q(0, 0.16, 0.72)`; lower and it eats the forehead), no `belt` = no belt, no `buckle`, no
  `bracer`. No `skirt` key = no skirt; `cloak` absent = no cloak.
- New keys: `ears` [length hd, degrees swept back] (elf ears; 0.5 hd shows at the play camera),
  `hair_long` (b height the hair at the back reaches), `long_sleeves`, `bust` (0 for men).
- `skirt` 3.55 is a tunic; 1.6 with a `robe` colour is an apron-robe (shopkeeper).
- `build: "male"` (Loomis male mannikin): shoulders ×1.1, ribcage wider and deeper, straighter
  waist, narrower pelvis, hip joints 0.38 b (female 0.42), smaller glutes, thicker neck, one flat
  chest plate. Two pectoral balls read as a bust at 3/4 view (the gap between them): use one.
  Default is the female figure; men also set `bust: 0`.
- **Rotation signs on both humanoid rigs:** +x swings a hanging arm *back* and tips the chest
  *forward*; −x reaches forward. The attack clips and the shamble preset had it backwards
  (arms reached behind) until 2026-12-09. Render `--action attack --frame 6 --yaw 90` to check.

## Polish (2026-12-09, hero-polish)

- **Colour edges:** `Skin._cut_materials` cuts faces along each material border (a vertex where
  the two scores cross on each edge, the face split between them) before the per-face material
  pick, which now sums each face's normalised corner scores. Necklines, cuffs and belts are smooth
  lines instead of face staircases. Applies to every skin model on its next rebuild (a few more tris along the borders).
- **Cloak in the walk:** `off` 18 ± 8 at `rate` 2, `phase` 0.75: furthest back (26°) as each leg
  is furthest back. The cloak rows also clear the skirt (`_skirt_r` + 0.15 b), or the skirt shows
  through the back of the cloak at rest.
- **Face:** painted eyebrows (`brow` colour, falls back to `hair`) at hd z 0.565 found with
  `reach`, and a lower lip ball at y −0.385. Brows higher than that hide under the helm rim.
