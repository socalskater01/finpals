# FINPALS training-data contract v1.1

Status: Phase 9B canonical numeric contract. The 1.0 contract, goldens, code, hashes and Phase 9A evidence remain historical and unchanged. This revision permits only the explicitly authorized detached 100,000-sample pilot, not full generation, training or inference. Teacher FINPALS-Teacher-1.0 remains frozen.

## Why 1.1 exists

Phase 9A revealed that Unity Mono retained intermediate precision in `d/(d+10f)` while the documented Python reference rounded the denominator to float32. For raw float32 distance 3.37754321, feature 58 (`reefDistance.value`) was Unity 0.2524786 / bits 1048659168 versus strict Python 0.25247857 / bits 1048659167. The teacher, raw input, enums, order, masks and targets were identical. Reinterpreting 1.0 would silently invalidate historical hashes. New dataset, encoder and generator bindings therefore define binary arithmetic precisely, without modifying the teacher or feature engineering.

## Authority and version binding

Every sample requires the complete `versions` object. Values are exact, case-sensitive strings:

| Key | Value |
|---|---|
| dataset | FINPALS-TrainingSample-1.1 |
| teacher | FINPALS-Teacher-1.0 |
| encoder | FINPALS-Features-1.1 |
| generator | FINPALS-DatasetGenerator-1.1 |
| observation | FishObservation-1.0-Phase5 |
| brainContext | FishBrainContext-TrainingProjection-1.0 |
| restrictions | FishActionRestrictions-1.0 |
| capabilities | FishCapabilities-1.0 |
| proposal | FishActionProposal-TrainingProjection-1.0 |
| memory | FishMemoryContext-TrainingProjection-1.0 |
| relationship | FishRelationshipContext-TrainingProjection-1.0 |

These are dedicated training bindings, independent of player-save schema numbers. Projection versions describe the fields retained below, not complete runtime/save objects. The observation binding identifies the frozen source semantics. This document, the explicit encoder, and `TrainingData/Contract-v1.1/feature-layout.tsv` jointly specify the wire representation. Any field meaning, mapping, ordering, normalization, bound, or padding change requires new appropriate schema/encoder versions and new reference fixtures. Do not silently migrate v1 samples.

`UtilityTeacherFreeze.Verify()` must pass before future collection/import sessions. The verification suite calls it before and after testing; it checks all 18 frozen source hashes, settings, and action vocabulary. Per-record validation replays the installed frozen teacher with default settings; it does not certify code provenance by itself. Do not bypass the freeze check when building a future importer.

## Record format and field reference

One UTF-8 JSON object per reference file. All declared fields are required, including zero/default fields. Nulls, unknown keys, duplicate keys, incorrect primitive types, missing keys, and incorrect array lengths are rejected. Enums, flags, masks, timestamps, counts, and bitsets are JSON integers; continuous values are JSON numbers. IDs are strings. The record and encoder have no scene-object fields or Unity value types. Only the Editor replay adapter references the runtime teacher and Unity vectors.

Top-level fields:

| Field | Purpose |
|---|---|
| versions | Exact schema and teacher bindings above |
| input | Detached observation, brainContext, restrictions, capabilityBits |
| acceptedTeacherProposal | Typed authoritative action and verified target label |
| analysis | winnerUtility, runnerUpUtility, utilityMargin, teacherQuality, eligibleActionCount |
| metadata | sampleId, requestId, source, scenario, notes, observedAtUnixMs, acceptedAtUnixMs, sequence |

### Input observation

| Field | Definition |
|---|---|
| fishId | Stable subject identity; verification only, never encoded |
| species, lifeStage, zone, dayPhase, lastAction | Numeric categories defined below |
| stats[7] | hunger, energy, stress, curiosity, bold, social, trust; finite 0â€“10 |
| position[2] | World x/y, finite âˆ’10000 through +10000 |
| flags[6] | scattering, courting, onPath, sleepy, resting, feeding; 0/1 |
| food | Point: mask, x, y, distance; dedicated nearest-food slot |
| player | present, interacting, calm, recentlyStartled (0/1), position Point |
| reefDistance, bubbleDistance, wallDistance | Metric: mask, value; finite distance 0â€“30000 |
| conditions | mask, population (0â€“10000), algae Metric (0â€“1), plantHeight Metric (0â€“30000), neglect Metric (0/1) |
| nearbyFish[3] | mask, fishId, species, lifeStage, available (0/1), distance (0â€“30000), relationship |
| objects[12] | mask, objectId, category, interactable (0/1), x, y, distance |

A **Point** contains `mask`, `x`, `y`, `distance`. Coordinates use the bounds above; distances are 0â€“30000. Distance must agree with Euclidean distance from the subject position within max(0.0001, expectedDistance Ã— 0.00001). Fish slots contain distance without a position; their geometric consistency cannot be reconstructed from this projection.

A **Metric** contains `mask` and `value`. Presence with value zero is valid and differs from absence. A **relationship** contains `mask`, `otherFishId`, `familiarity`, `affinity`, `rivalry` (0â€“10), and `kindBits` (0â€“3). Relationship IDs must match the corresponding observed fish. Relation kind bit 0 means Parent, bit 1 means BreedingPartner.

The player state is authoritative: interacting implies present; calm implies interacting; a position may exist only while interacting. RecentlyStartled is independent and can outlast a gesture. ApproachPlayer additionally requires interacting, a valid position, calm, and not recently startled. Legacy observations without an authoritative player record or with only untyped inspection fallback positions are outside this contract.

### Brain context and restrictions

`brainContext` contains `hungerToEat`, `energyToRest`, `energyToWake` (0â€“10, rest â‰¤ wake), `nearestRelationship`, and exactly three `memories` slots. A present nearestRelationship must match the first nearby-fish slot's relationship. It may be absent, matching runtime contexts without the optional memory provider.

Each memory has `mask`, `memoryId`, `subjectFishId`, `type`, `valence`, `category`, `importance` (integer 0â€“10), and `ageMs`. Age is relative to the observation, integer 0â€“315360000000 milliseconds (ten 365-day years), and cannot exceed observedAtUnixMs. This bound is a v1 validation limit, not a gameplay-memory eviction change. Subject must be the observed fish. Type/valence/category must agree with confirmed gameplay memory semantics below. IDs, event prose, recall counts, optional event values, and unrelated/future-subject memories are not model features. The projection intentionally excludes fields the frozen behavior teacher never uses.

`restrictions` contains actionLock, owner, interruptible (0/1), continuingAction (training action enum). Explicit protected/external locks remain representable. During replay, both explicit context restrictions and restrictions inferred by the frozen teacher from observation flags apply. Passing validation is permission to retain a label, never permission to execute an action.

`capabilityBits` is an integer 0â€“1048575. Its twenty bit positions are mapped explicitly below. A selected non-Abstain action must have its bit enabled. Advertising a capability does not install an ability.

### Proposal and analysis metadata

`acceptedTeacherProposal` contains action, target, targetIndex, targetId, subjectFishId, requestId, sequence, createdAtUnixMs, positionMask, x, y, urgency, confidence. Subject/request/sequence must match input/metadata, and createdAtUnixMs must equal observedAtUnixMs. Urgency and confidence are finite 0â€“1. No target-position mask means x=y=0. Every field must exactly match the semantic result of replaying the frozen teacher. Replay necessarily creates a fresh internal request GUID; comparison retains the record's verified transport request ID rather than treating the newly allocated GUID as behavior.

`analysis` holds finite winner/runner-up utilities and margin in 0â€“1, quality enum, and eligibleActionCount 0â€“8. These must exactly match the frozen teacher's evaluation. They are **not model inputs**. Quality is 0 Ambiguous, 1 Competitive, 2 Clear. The current frozen teacher reports Ambiguous for no winner or margin below 0.03, Competitive below 0.15, otherwise Clear. Validation uses teacher replay rather than a second implementation of that policy. No sample weights, rejection by quality, soft-label policy, filtering, or rebalancing are chosen in Phase 8.

Metadata sampleId/requestId and all identity fields must be nonblank, at most 128 characters. requestId must parse as a GUID. source is nonempty, at most 128 characters; scenario is at most 128; notes at most 1024. Timestamps are UTC Unix milliseconds, observation >0 and â‰¤253402300799999. Acceptance must be between observation time and observation+4000 ms inclusive. Sequence is a nonnegative 64-bit integer. Staleness is relative to the recorded acceptance time, **not today's clock**, so historical samples remain replayable. Freshness/state-current evidence for future live collection must be checked at acceptance; an offline record alone cannot independently attest that a scene has not changed.

Display names, prose/state sentences, save data, absolute timestamps, request/sample IDs, scenario names, quality, utilities, proposal outputs, and identity strings are excluded from the feature vector. IDs remain in the raw `input` object for ordering and validation only. No Unity assembly is needed to read the JSON.

## Stable enum and bit mapping

All lists below are indexed from 0. Wire mappings do not depend on runtime enum insertion order; the replay bridge uses explicit arrays.

| Field | Ordered values |
|---|---|
| action | Abstain, Explore, Rest, SeekFood, Flee, ApproachPlayer, Socialize, InspectLocation, InspectObject |
| target | None, Food, NearbyFish, Player, Location, Object |
| species | Unknown, goldfish, clownfish, angelfish, betta, seahorse, discus, pufferfish, pygmy, lionfish, seadragon, gildfin |
| lifeStage | Fry, Juvenile, Adult, Elder |
| zone | Unknown, BottomLeft, BottomRight, TopLeft, TopRight |
| dayPhase | Unknown, Day, Night |
| lastAction | Unknown, Explore, SeekFood, Rest, Flee, Court |
| actionLock | None, Flee, Courtship, Traversal, ProtectedFeeding, ProtectedPath, External, Ambiguous |
| owner | Controller, Flee, Courtship, ScriptedRoute, Feeding, External, Unclear |
| object category | UnknownDecoration, Castle, Plant, Reef, BubbleSource, Other, Food, Wall |
| memory type | FedByPlayer, StartledByPlayer, SoothedByPlayer, Born, Renamed, StageChanged |
| memory valence | Neutral, Positive, Negative |
| memory category | Player, LifeEvent |
| quality | Ambiguous, Competitive, Clear |

Capability bit order 0â€“19: Explore, Rest, SeekFood, Flee, ApproachPlayer, Socialize, InspectLocation, InspectObject, Hide, Play, FollowFish, AvoidFish, UseSpeciesAbility, Speak, Inflate, AnchorToPlant, HideInAnemone, Camouflage, Burrow, CleanOtherFish. Only the first eight are teacher action classes; Abstain has no required capability.

FedByPlayer/SoothedByPlayer are Positive Player; StartledByPlayer is Negative Player; Born/StageChanged are Positive LifeEvent; Renamed is Neutral Player. Importance may differ from its initial event default but must remain within 0â€“10.

## Bounded slots, order, and masks

- Nearby fish: exactly 3 allocated slots, active prefix sorted ascending distance, then fishId with ordinal case-sensitive comparison. No duplicates and no subject fish in its own nearby slots.
- Objects: exactly 12 allocated slots, active prefix sorted ascending distance then objectId ordinal. No duplicated object IDs.
- Important memories: exactly 3 allocated slots, active prefix sorted descending importance, ascending ageMs (newest first), then memoryId ordinal. This mirrors the existing important-memory selection order; no duplicate memory IDs.
- Fish and object IDs have separate namespaces. Memory IDs are unique within memory slots. The validator never sorts, truncates, clamps, fills, or repairs input.
- Every mask is integer 0 or 1. An empty slot is completely zero-valued, with empty strings and empty nested records. Nulls and nonzero hidden payload are invalid, even when masked out. Nested optional metric and relationship masks follow the same rule.
- Masked categorical features encode all zeros. A present category 0 encodes a 1 in category 0, so an unknown-but-present value does not mean an empty slot.
- Existing source limits remain unchanged. The future collector must faithfully project a current authoritative snapshot; collection is not implemented here.

## Target label representation

| Action | Target enum | Index | Identity / position |
|---|---|---|---|
| Abstain, Explore, Rest, Flee | None (0) | âˆ’1 | empty ID, positionMask=0, x=y=0 |
| SeekFood | Food (1) | 0 | Dedicated food slot must be present; empty targetId; exact food position |
| ApproachPlayer | Player (3) | 0 | Dedicated player position slot; approachable state; empty targetId; exact position |
| Socialize | NearbyFish (2) | 0â€“2 | Present available fish, exact ID; no position in this projection |
| InspectLocation | Location (4) | 0â€“11 | Present interactable Reef object; exact object ID and position |
| InspectObject | Object (5) | 0â€“11 | Present interactable object excluding Reef, Food, Wall; exact ID and position |

The model's future outputs can be an action class plus the relevant bounded target slot. No neural GUID output is required. The object category is read from the referenced slot. SeekFood uses its own position slot because nearest food can be known even when the 12-object cap excludes it. No persistent food identity is invented. Target IDs must agree with the selected slot and the teacher's actual selection, not merely name any valid object/fish.

## Feature vector: 398 float32 values

The complete zero-based ordered list is `TrainingData/Contract-v1.1/feature-layout.tsv`. The encoder appends fields explicitly; it does not discover features by reflection or dictionary iteration.

| Inclusive indices | Contents |
|---|---|
| 0â€“6 | Seven stats |
| 7â€“18 | Species one-hot (12) |
| 19â€“22 | Life stage one-hot (4) |
| 23â€“27 | Zone one-hot (5) |
| 28â€“30 | Day phase one-hot (3) |
| 31â€“36 | Last observed action one-hot (6) |
| 37â€“38 | Subject x/y |
| 39â€“44 | Six state flags |
| 45â€“48 | Food mask, x, y, distance |
| 49â€“56 | Player flags (4), position mask/x/y/distance (4) |
| 57â€“62 | Reef, bubble, wall metric mask/value pairs |
| 63â€“70 | Conditions mask, population, algae/plantHeight/neglect mask/value pairs |
| 71â€“73 | Hunger/rest/wake thresholds |
| 74â€“81 | Lock one-hot (8) |
| 82â€“88 | Owner one-hot (7) |
| 89 | Interruptible |
| 90â€“98 | Continuing-action one-hot (9) |
| 99â€“118 | Twenty capability bits |
| 119â€“124 | Nearest relationship: mask, familiarity, affinity, rivalry, Parent bit, BreedingPartner bit |
| 125â€“199 | Three fish slots Ã—25: mask, species(12), stage(4), available, distance, relationship(6) |
| 200â€“355 | Twelve object slots Ã—13: mask, category(8), interactable, x, y, distance |
| 356â€“397 | Three memory slots Ã—14: mask, type(6), valence(3), category(2), importance, age |

Normalization is pure and never writes gameplay state:

| Raw field | Encoding |
|---|---|
| 0â€“10 stats, thresholds, relationship values, importance | x / 10 |
| Coordinates | x / 10000; signed âˆ’1 through +1 |
| Distances, plant height | d / (d + 10); bounded [0,1) |
| Population | n / (n + 10) |
| Memory age | seconds=ageMs/1000; seconds/(seconds+120) |
| Algae | Already 0â€“1, unchanged |
| Binary flags, masks, neglect, capability bits | 0/1 |
| Categories | Fixed-width one-hot, masked all-zero if absent |

## Numeric Semantics

This section is normative. Exactly 398 feature meanings and indices are preserved. All model inputs use `CanonicalFeatureEncoder`; no feature group uses a separate arithmetic policy.

1. Validate the raw typed record first. Reject nonfinite/out-of-range fields, bad masks and impossible states. The clamp below is not permission to repair invalid observations.
2. Decode every DTO `float` raw field to IEEE-754 binary32, round-to-nearest ties-to-even (including JSON input). Widen that stored value exactly to binary64. Integer counts/importance/timestamps remain integers until the specified binary64 conversion; valid bounds are below 2^53. Python must call `f32` on raw float fields before widening; interpreting their JSON decimals directly as exact double inputs is incorrect.
3. `D(x)` denotes the exact widened raw value or integer converted to binary64. `ADD(a,b)` and `DIV(a,b)` each round to binary64 at their operation boundary, nearest ties-to-even. Unity explicitly stores/loads binary64 bits at these boundaries; Python uses IEEE binary64 with explicit storage round trips. No extended-register precision, fused operations, reassociation or fast-math transformations are permitted.
4. Compute these operations in this order:
   - Stats, thresholds and relationship values: `DIV(D(x), 10.0)`.
   - Memory importance: `DIV(D(integerImportance), 10.0)`.
   - Coordinates: `DIV(D(x), 10000.0)`.
   - Distances and plant height: `denominator = ADD(D(d), 10.0)`, then `DIV(D(d), denominator)`.
   - Population: `denominator = ADD(D(n), 10.0)`, then `DIV(D(n), denominator)`.
   - Memory age: `seconds = DIV(D(ageMs), 1000.0)`, `denominator = ADD(seconds, 120.0)`, then `DIV(seconds, denominator)`.
   - Algae: exact widening of its raw binary32 value. Masks, flags, neglect, capability bits, and one-hot entries: exact binary64 0 or 1. Absent values and masked categories produce zero; padding must already be canonical.
5. Require a finite binary64 result. First compare against the lower bound and replace if smaller; then compare against 1.0 and replace if larger. The lower bound is -1.0 for all x/y coordinates and 0.0 for every other feature.
6. Convert the clamped result ONCE to binary32, nearest ties-to-even. Physically store its 32 bits. Canonicalize either signed zero to positive zero (0x00000000). Do not round other intermediate normalized values to float32. The initial raw-field binary32 decoding is separate from this one final feature rounding.
7. The 398 emitted binary32 values are the authority. JSON decimals, formatting and locale are never hashed.

Implementations: `Assets/Editor/TrainingV11/CanonicalNumbers.cs`, `CanonicalFeatureEncoder.cs`, and `TrainingData/Contract-v1.1/reference_encoding.py`. Future platforms must run the same byte-exact goldens/stress checks before acceptance; this phase certifies the tested Unity Editor/Python environment, not untested iOS/IL2CPP backends.

The normalized representation is intentionally a model feature contract, not a lossless archive of every raw float. Very close raw inputs can collapse to the same float32 vector. Retain raw inputs and labels for future conflict analysis; equal fingerprints are duplicate-input candidates, not permission to delete records automatically.

## Validation and replay

`TrainingContractV11.Validate` returns an empty error array on success or the first diagnostic reason on failure. `RequireValid` throws FormatException for invalid samples. Both encoding and serialization require validation. JSON deserialization additionally enforces strict field/type/array shape and a 256 Ki-character input limit (all reference files are much smaller).

Validation rejects wrong bindings, invalid enums/bitsets, NaN/Infinity, out-of-range values, malformed masks, null/missing/extra JSON fields, non-prefix padding, unsorted/duplicated IDs, impossible geometry, inconsistent player state, malformed memories/relationships, missing/unavailable/out-of-range targets, mismatched subjects/requests/sequences, stale acceptance, unavailable action capabilities, and restriction violations. It reconstructs an immutable detached runtime observation only **after** checking raw input, preventing constructor sanitation from concealing invalid records. It then evaluates the default frozen teacher and compares the full proposal projection and quality analysis exactly. A merely legal but non-winning action is rejected too.

Replay may allocate managed objects and transport GUIDs, but never queries scenes, consumes Unity gameplay RNG, writes saves or executes proposals. New code is Editor-only under `Assets/Editor/TrainingV11` and `Assets/Editor/PilotV11`. Verification/generation jobs require explicit start, reject Play mode, and remove Editor subscriptions on completion, failure, assembly reload and quitting.

The typed input DTOs and semantic validator/teacher bridge are reused unchanged. A private explicit temporary 1.0 envelope allows reuse of semantic checks after 1.1 bindings are verified; the old numeric encoder is never used for 1.1 model features. The wire `versions.generator` is mandatory and checked before conversion to the shared DTO; its exact constant is retained by the 1.1 serializer. Wrong/missing/mixed versions are rejected. Use the 1.1 serializer for these DTOs, never generic JSON serialization as the wire contract.

## Fingerprint and JSON round trip

Fingerprint = lowercase SHA-256 hex of these bytes in sequence:

1. UTF-8 `FINPALS-Features-1.1` followed by one LF byte (no BOM, no length-prefixed string).
2. Little-endian signed int32 feature count, 398.
3. 398 little-endian IEEE-754 float32 values in the documented order; canonical positive zero.

No filesystem order, GUID, sample ID, absolute timestamp, proposal, quality, or analysis metadata is hashed. Relative memory age is intentionally a feature and therefore participates. Identity strings determine stable slot ordering before encoding, but are not themselves embedded in the vector/hash. Fingerprints group model inputs only; teacher/schema compatibility must still be checked separately.

JSON serialization sorts object keys ordinally, preserves array order, writes compact invariant-culture numbers, and round-trips exactly through the approved serializer. Floats must round-trip to the same float32 values; utilities are compared exactly. A trailing newline in reference files is not part of canonical JSON. Python readers use ordinary JSON arrays/objects and numbers; int64 metadata should remain integers. The pilot contains one canonical sample per UTF-8 line, no BOM, LF termination. Golden/stress reference wrappers contain `sample`, base64 `float32LE` (exactly 1592 bytes) and `fingerprint`; wrappers are test artifacts, not additional training fields.

## Ten fixed reference samples

| Scenario | Expected action | Target | Quality |
|---|---|---|---|
| starving-food | SeekFood | Food slot 0 | Clear |
| critical-rest | Rest | None | Clear |
| active-flee | Flee | None | Clear |
| social-bond | Socialize | Fish slot 0 | Clear |
| curious-object | InspectObject | Castle slot 0 | Competitive |
| curious-landmark | InspectLocation | Reef slot 0 | Competitive |
| trusted-player | ApproachPlayer | Player slot 0 | Clear |
| negative-memory | Explore | None | Ambiguous |
| protected-courtship | Abstain | None | Ambiguous |
| protected-traversal | Abstain | None | Ambiguous |

These cases were authored with fixed inputs and explicit expected actions, then checked against the frozen teacher. Reference JSON, full utilities, margins, and fingerprints are stored in `TrainingData/Contract-v1.1/goldens`. The recent negative-memory case has a 0.009 margin; removing that memory changes its winner to ApproachPlayer. Further in-memory checks cover Socialize slot 1 and InspectObject slot 4. They are verification cases, never appended to a dataset.

Golden distribution: Abstain 2, every other action 1; Clear 5, Competitive 2, Ambiguous 3. This deliberately small coverage set is not evidence of future dataset balance. `TrainingDistribution` can count validated action/quality labels without filtering, weighting, collection, or rebalancing. The one-time reference authoring helper refuses to overwrite existing JSON baselines; verification does not rewrite them.

## Repeatable checks and authorized pilot

`NumericContractVerification.Begin()` explicitly authors ten new goldens and 10,000 boundary cases and refuses to overwrite existing reference evidence. `python TrainingData/Contract-v1.1/verify_numeric.py` verifies all 3,983,980 feature values by raw bytes and fingerprints, including JSON formatting and emission-clamp probes. Unity checks en-US, fr-FR and de-DE cultures, semantic replay, round trips, invalid bindings and leakage. Historical 1.0 validators/goldens remain available unchanged.

Only after the numeric report passes may `Finpals.PilotV11.FishPilotGeneratorV11.Begin()` run. It uses the unchanged `FishPilotStates` input logic, seed 9102026, 100,000 unique samples, full deterministic regeneration and all-record readback/replay. Dataset sidecar binds generator 1.1, teacher 1.0 and contract/encoder 1.1. `python TrainingData/Pilot-v1.1/validate_pilot.py` requires all 100,000 exact hashes, 100 full vector comparisons, and equality to 9A raw inputs, metadata, labels and quality analysis. No alternate numeric mode exists.

Version authority is frozen by `TrainingData/Pilot-v1.1/contract-v1.1-freeze.json` after acceptance. Changes require a new version and fixtures. Do not overwrite 1.0 or 1.1 historical results.

## Storage and future work

Keep the JSONL debug contract unchanged. Report measured bytes per record and project 1m/5m/10m totals from the pilot. For later training, recommend bounded NumPy shards containing 398 little-endian float32 inputs, typed targets, sample IDs and version manifests, alongside compressed JSONL audit shards. This is a recommendation only; no compact-format exporter, dataset split, full generation, neural training, model or live control is authorized here.
