# FINPALS compact dataset — Phase 9C

This describes storage and validation of the authorized **2,000,000 unique-input dataset**. It does not change the frozen training contract or authorize model training.

## Frozen authority

- Teacher: `FINPALS-Teacher-1.0`
- Contract: `FINPALS-TrainingSample-1.1`
- Encoder: `FINPALS-Features-1.1`
- Generator numeric/scenario semantics: `FINPALS-DatasetGenerator-1.1`
- Compact container: `FINPALS-NPY-Shards-1.0` (storage identifier only)
- Seed: **9102026**

The frozen `FishPilotStates` generates detached inputs in candidate-index order using its existing xorshift32 streams and 20 strata. Inputs are never selected by teacher action/quality. No action quotas, class equalization, quality filtering, or weighting are applied. The frozen teacher assigns labels; the frozen 1.1 public encoder performs complete validation and independent teacher replay before returning features. The exporter never sanitizes rejected records. Duplicates use the authoritative 1.1 model-input fingerprint; generation continues until the accepted unique count is reached.

All 398 feature names, indices and binary64-to-final-binary32 arithmetic remain exactly as defined in `FINPALS-TRAINING-DATA-CONTRACT-v1.1.md`. The exporter packs the returned floats without recomputing normalization. Its binary fingerprint framing is byte-equivalent to the frozen encoder: UTF-8 encoder identifier plus LF, int32 LE 398, then 1592 feature bytes. Every compact row is later rehashed independently in Python. Tests additionally compare directly against the frozen fingerprint API.

## Location and layout

`TrainingData/Full-v1.1-2M/` is outside Assets, so Unity never imports dataset arrays.

There are **40 shards × 50,000 rows**, named `shards/shard-0000` through `shard-0039`. Arrays use standard NPY v1.0 headers, little-endian numeric values, C-contiguous row-major order, and no pickle/object arrays. Each shard metadata file binds its versions, index, row count, array dtypes/shapes, byte sizes and SHA-256 checksums. All rows inherit this explicit immutable version binding; no mixed-version shards are accepted.

| File | dtype / row shape | Meaning |
|---|---|---|
| features.npy | float32 LE / 398 | The **only model-facing input vector** |
| actions.npy | uint8 / scalar | Action label 0–8 |
| targets.npy | int16 LE / 2 | Target type and slot; None has slot −1 |
| quality.npy | uint8 / scalar | Ambiguous=0, Competitive=1, Clear=2 |
| analysis.npy | float32 LE / 5 | Winner utility, runner-up utility, margin, urgency, confidence |
| eligible.npy | uint8 / scalar | Teacher eligible-action count |
| splits.npy | uint8 / scalar | Train=0, Validation=1, Test=2 |
| fingerprints.npy | uint8 / 32 | Canonical model-input SHA-256 bytes |
| candidate_ids.npy | int64 LE / scalar | Deterministic source candidate index; never a model feature |
| target_positions.npy | float32 LE / 2 | Raw teacher target x/y, when present |
| target_position_masks.npy | uint8 / scalar | Whether target x/y is present |

Payload is **1669** bytes per sample before NPY/JSON headers; measured metadata is authoritative. The exact sum is specified by these dtypes/shapes and verified by NumPy. Labels and analysis are deliberately separate arrays. Presence/availability/interactability masks needed to interpret targets already occupy the frozen feature indices; they are not inserted into or appended to the feature vector.

Action mapping: Abstain=0, Explore=1, Rest=2, SeekFood=3, Flee=4, ApproachPlayer=5, Socialize=6, InspectLocation=7, InspectObject=8.

Target mapping: None=0, Food=1, NearbyFish=2, Player=3, Location=4, Object=5. Food/Player use slot 0. NearbyFish uses slots 0–2. Location/Object refer to the existing typed object slots 0–11; Location requires Reef category. Slot positions remain the frozen distance/ID ordering. The selected slot is a label, not an added feature. IDs can be reconstructed from the candidate and appear in the audit, but no GUID or identity string is encoded into model inputs.

## Deterministic splits

Read the first eight raw fingerprint bytes as an unsigned 64-bit **big-endian** integer. Compute its remainder modulo 10,000:

- 0–8,999: Train (90% expected)
- 9,000–9,499: Validation (5% expected)
- 9,500–9,999: Test (5% expected)

No shuffle, filesystem order or random seed is involved in split assignment. The same model-input fingerprint always gets the same split, including in future exports using this rule. Global uniqueness prevents identical inputs across splits. Actual proportions fluctuate around the targets. This rule protects exact-input separation; it is not a separate grouping rule for approximate/related inputs.

## Audit and replay

Exactly **10,000** canonical 1.1 JSONL records are retained at accepted global rows 0, 200, 400, …, 1,999,800. `audit/indices.tsv` connects each audit record to its global row, source candidate, fingerprint and split. These cover every shard. The audit is not a duplicate full dataset and is not appended to the training arrays.

The Python verifier independently re-encodes every audit record through the frozen 1.1 reference and compares all 398 feature bytes, actions, targets, utilities, quality, positions, fingerprints and split assignments. No tolerance is used for model features or labels. Raw float JSON fields decode to binary32 as required by contract 1.1; decimal rendering is not authority.

Shards **0, 7, 19, 39** are regenerated from their stored candidate indices through the same frozen code. Their NPY headers and every payload byte are compared directly against the originals; deterministic shard metadata must also match. Regeneration produces no retained duplicate shard files. Full regeneration of 2m twice is not performed.

## Streaming loader and verification

`loader.py` requires NumPy only and uses read-only memory mapping. `Dataset.iter_batches(batch_size=4096, split=None)` returns `features`, `action`, `target`, `quality`, `sample_weight`, `split`, and separate audit/analysis fields. `sample_weight` is a vector of ones; no quality-dependent weighting is implemented. Only `features` should be passed to a student model.

`verify_dataset.py` checks every file hash, every stored feature fingerprint, all split assignments, global uniqueness, finite/range/mask/capability/restriction/target consistency, and exact audit interoperability. It also recomputes streaming feature statistics and split distributions. It never loads the entire feature matrix into RAM: batches contain at most 4096 rows; a compact 64 MB fingerprint array supports the global 2m uniqueness test. Aggregate float64 means/stddev comparisons allow only reduction-order rounding (1e-10 absolute); this is unrelated to bit-exact feature/hash/label verification.

`analysis.json` retains the original pilot conditional definitions, statistics, all quality classes, per-split distributions, and target-slot selections/exposures. Target-slot warnings are reported without changing teacher ranking, ordering or the generator. Constants are checked against the 28 expected Phase 9B constant features.

## Checksums and acceptance

`checksums/files.json` lists every shard array and shard metadata file with relative filename, sample count, bytes and SHA-256. The dataset checksum summary is SHA-256 over the filename-sorted UTF-8 lines `filename<TAB>sample_count<TAB>byte_size<TAB>sha256<LF>`. This is a dataset-container checksum; it does not replace per-record model-input fingerprints. Audit and report hashes are separately included in the final authoritative manifest.

`FINPALS-DATASET-2M-v1.1.json` is written only after generation, Python verification, selected-shard byte comparison, frozen-history checks, leakage checks and save/RNG checks pass. `metadata.json` records the Unity generation result; the final manifest records complete acceptance.

## Execution and performance

All exporter C# files are Editor-only under `Assets/Editor/FullDatasetV11`. Work starts explicitly in Edit mode, runs on bounded detached worker batches, and consumes results in candidate order. Benchmarks favored one worker over 4/8/12 on the tested Mono runtime because extra workers increased contention. Reload/quit cleanup cancels and joins pending work and removes the update subscription. Entering Play aborts generation. No scene capture, action execution, save writes, gameplay RNG, UI change, neural training, Sentis or ONNX is introduced.

The 5,000-row preflight is isolated under `preflight/` and excluded from the authoritative 2m count. It checked the same compact format with 1,000 audit records and full small-shard regeneration. Shard write throughput measures packing, hashing, buffered writes and flush time; total generation throughput also includes validation, replay, statistics and scheduling. Managed-memory readings cover the whole Editor, not just the exporter; unsupported OS peak-memory readings are reported as unavailable.
