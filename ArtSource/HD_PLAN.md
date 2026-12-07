# FINPALS 4x HD art upgrade (128 PPU, 1920x1080 pixel grid)

Started 2026-12-06. Checkpoint before the upgrade: commit e86b47d.

## Pipeline (keep using this for every future asset)
- `hd_kit.py`: generic 1x -> 4x redraw (EPX x2, smooth silhouette, 2px clean outline,
  ramp-dithered shading, busy textures kept crisp). Palette in = palette out (keys survive).
- `hd_pipeline.py`: walks Assets art, archives the 1x original to `ArtSource/px1x/<same path>`,
  writes the 4x version over the asset (GUID kept), records `ArtSource/hd_manifest.json`
  (path, scale, 1x PPU, out hash). Re-runnable: a PNG whose hash differs from the manifest is
  treated as a new 1x source (an art script re-ran) and is archived + upscaled again.
  Native-painted folders are listed in NATIVE and skipped.
- Unity `FINPALS > HD > Apply HD Import Settings` (Editor/HDArtImporter.cs): reads the manifest,
  sets PPU = 1x PPU * 4, scales sprite borders/rects/pivots, max texture size.
- Native 4x painters (real extra detail, not upscaled): fish_kit DETAIL, prop_kit DETAIL, ...

## Engine
- PixelPerfectCamera: assetsPPU 128, ref 1920x1080 (Tank + Hatchery)
- PixelCanvasScaler: ratio * refX/480 (already)
- World-pixel FX (DepthFX _Pixels, caustics, 1/32 snaps): move to 128 where it reads better
- Tilt + depth frames: runtime rotation/scale instead of pre-drawn sets (memory)
- Gene fish: kept the per-frame tone/pattern/eye/effect tile system (OffspringContentBuilder);
  it is scale-aware (K = PPU/32: patterns laid out in art pixels on the fine grid, 2px outline
  band, 2px sparkles, HD catch-light kept in the eye layer). Memory is held down by dropping the
  tilt + depth frames (~10x fewer frames per species) instead of the packed-texture redesign.
  If atlas memory grows too much later, pack tone/part into one RGBA texture per frame.

## Status
- [x] engine switch (Px helper: Px.PPU 128 snaps, Px.ArtW/ArtH keep UI layout in art pixels)
- [x] hd_pipeline + importer, generic pass over all art (1,005 sprites)
- [x] runtime tilt/depth (SwimAnimation: rotate + {1,.85,.70} scale when arrays are empty;
      noTilt for the puffed puffer); prefab tilt/depth arrays cleared
- [x] gene builder made scale-aware (see Engine), atlases rebuilt
- [x] native fish (fish_hd.py: fish_kit DETAIL=4, seahorses, goldfish 4x, sunveil, turn frames)
- [x] deleted the obsolete Art/Fish/**/Depth85, Depth70 and tilt_*.png (1,412 frames)
- [x] fluid motion (SwimAnimation): beat rate follows speed with a 0.8 floor, burst-and-coast
      (accelerating = brisk beats; slowing = finish the stroke, hold the straight-tail frame and
      glide), SmoothDamp pitch, speed-scaled turns, eased depth-size changes
- [x] pufferfish: round leopard spots instead of square noise blocks
- [x] 3D turns (fish_turn_frames.py): 4 frames each way, head yaws toward the viewer with
      perspective (head end grows, tail shrinks), light rolls off toward the tail, the far eye
      peeks over the snout (found from the catch-light key), see-through fins keep their alpha;
      SwimAnimation swells the fish 5% mid-turn. HDArtImporter forces native frames to Single
      sprites (new PNGs arrived auto-sliced/trimmed). Builders unload assets before rewriting
      atlases (Windows IO error 1224 = file still memory-mapped). Gene atlases now ~409 MB RGBA.
- [x] props: hd_rotations.py (upscale the upright frame once, rotate the 4x image to every tilt:
      straight crisp edges; 26 families incl. UFO); decor Row85/Row70 refs cleared, Decoration
      skips lower-res row copies
- [x] merchants: Sheldon native (hermit_crab_art.py --hd, s=4 sprite / s=8 portrait, prop_kit
      render(line=) + hd_light volume); Olive redrawn natively (olive_hd_art.py)
- [x] seagrass: Seagrass.cs paints at 4x (K=4, blade maths still in art texels); Grass clips +
      AlgaeFX sprites through the HD pipeline
- [x] critters natively: starfish + octopus (critter_art.py --hd, prop_kit DETAIL=4), snail
      (snail_art.py --hd), jellyfish (jelly_art.py --hd: translucent bell, scalloped rim, oral arms),
      orca + his bubbles (orca_art.py --hd, s=4 body, round eye, 2px edge)
- [x] turtles: turtle3d_art.py - an analytic ellipsoid model ray-cast at 4x: stroke, 16-step
      barrel roll (top shell -> belly), 7-step yaw turn; BabyTurtle.cs real turns, rolls, bubble wake
- [x] AlgaeLayer renders at K=2 (64 PPU)
- [x] soft art (hd_soft.py): prop / gift / pot / jelly glows + ink cloud re-sampled as smooth fields
      with a fine ordered dither
- [x] care items native: care_hd_art.py (plants x3 kinds x4 stages x2 frames, hoop, ball, cleaner
      shrimp, party hat, seasonal snowman / blossom / pail / pumpkin + shop pictures);
      toys_hd_art.py runs toys_art.py's designs on a fine canvas (smooth strokes, 2px outlines);
      request_bubbles_art.py: a unique emblem per fish request (incl. new req_golden).
      care_art.py / toys_art.py now refuse to run without --1x so they can't overwrite HD art.
- [x] unused decor Row85/Row70 copies deleted (388 files; prop_rows.py marked obsolete)
- [x] UI consistency: buttons are either the gold primary (GoldPrimaryButton) or the standard
      secondary (dark fill, seafoam rim) - no more dark-with-gold/lilac rims
- [ ] review pass (screens: tank, shop, Sheldon, Olive, title, hatchery, photo)
