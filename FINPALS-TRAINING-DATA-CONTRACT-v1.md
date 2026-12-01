# FINPALS training-data contract v1

Status: Phase 8 reference contract. Exactly ten hand-authored fixtures, **not a training dataset**. No collector, bulk exporter, neural model, training pipeline, inference runtime, dialogue/UI change, or live executor is introduced.

## Authority and version binding

Every sample requires the complete `versions` object. Values are exact, case-sensitive strings:

| Key | Value |
|---|---|
| dataset | FINPALS-TrainingSample-1.0 |
| teacher | FINPALS-Teacher-1.0 |
| encoder | FINPALS-Features-1.0 |
| observation | FishObservation-1.0-Phase5 |
| brainContext | FishBrainContext-TrainingProjection-1.0 |
| restrictions | FishActionRestrictions-1.0 |
| capabilities | FishCapabilities-1.0 |
| proposal | FishActionProposal-TrainingProjection-1.0 |
| memory | FishMemoryContext-TrainingProjection-1.0 |
| relationship | FishRelationshipContext-TrainingProjection-1.0 |

These are dedicated training bindings, independent of player-save schema numbers. Projection versions describe the fields retained below, not complete runtime/save objects. The observation binding identifies the frozen source semantics. This document, the explicit encoder, and `Captures/TrainingContractV1/feature-layout.tsv` jointly specify the wire representation. Any field meaning, mapping, ordering, normalization, bound, or padding change requires new appropriate schema/encoder versions and new reference fixtures. Do not silently migrate v1 samples.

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
| stats[7] | hunger, energy, stress, curiosity, bold, social, trust; finite 0–10 |
| position[2] | World x/y, finite −10000 through +10000 |
| flags[6] | scattering, courting, onPath, sleepy, resting, feeding; 0/1 |
| food | Point: mask, x, y, distance; dedicated nearest-food slot |
| player | present, interacting, calm, recentlyStartled (0/1), position Point |
| reefDistance, bubbleDistance, wallDistance | Metric: mask, value; finite distance 0–30000 |
| conditions | mask, population (0–10000), algae Metric (0–1), plantHeight Metric (0–30000), neglect Metric (0/1) |
| nearbyFish[3] | mask, fishId, species, lifeStage, available (0/1), distance (0–30000), relationship |
| objects[12] | mask, objectId, category, interactable (0/1), x, y, distance |

A **Point** contains `mask`, `x`, `y`, `distance`. Coordinates use the bounds above; distances are 0–30000. Distance must agree with Euclidean distance from the subject position within max(0.0001, expectedDistance × 0.00001). Fish slots contain distance without a position; their geometric consistency cannot be reconstructed from this projection.

A **Metric** contains `mask` and `value`. Presence with value zero is valid and differs from absence. A **relationship** contains `mask`, `otherFishId`, `familiarity`, `affinity`, `rivalry` (0–10), and `kindBits` (0–3). Relationship IDs must match the corresponding observed fish. Relation kind bit 0 means Parent, bit 1 means BreedingPartner.

The player state is authoritative: interacting implies present; calm implies interacting; a position may exist only while interacting. RecentlyStartled is independent and can outlast a gesture. ApproachPlayer additionally requires interacting, a valid position, calm, and not recently startled. Legacy observations without an authoritative player record or with only untyped inspection fallback positions are outside this contract.

### Brain context and restrictions

`brainContext` contains `hungerToEat`, `energyToRest`, `energyToWake` (0–10, rest ≤ wake), `nearestRelationship`, and exactly three `memories` slots. A present nearestRelationship must match the first nearby-fish slot's relationship. It may be absent, matching runtime contexts without the optional memory provider.

Each memory has `mask`, `memoryId`, `subjectFishId`, `type`, `valence`, `category`, `importance` (integer 0–10), and `ageMs`. Age is relative to the observation, integer 0–315360000000 milliseconds (ten 365-day years), and cannot exceed observedAtUnixMs. This bound is a v1 validation limit, not a gameplay-memory eviction change. Subject must be the observed fish. Type/valence/category must agree with confirmed gameplay memory semantics below. IDs, event prose, recall counts, optional event values, and unrelated/future-subject memories are not model features. The projection intentionally excludes fields the frozen behavior teacher never uses.

`restrictions` contains actionLock, owner, interruptible (0/1), continuingAction (training action enum). Explicit protected/external locks remain representable. During replay, both explicit context restrictions and restrictions inferred by the frozen teacher from observation flags apply. Passing validation is permission to retain a label, never permission to execute an action.

`capabilityBits` is an integer 0–1048575. Its twenty bit positions are mapped explicitly below. A selected non-Abstain action must have its bit enabled. Advertising a capability does not install an ability.

### Proposal and analysis metadata

`acceptedTeacherProposal` contains action, target, targetIndex, targetId, subjectFishId, requestId, sequence, createdAtUnixMs, positionMask, x, y, urgency, confidence. Subject/request/sequence must match input/metadata, and createdAtUnixMs must equal observedAtUnixMs. Urgency and confidence are finite 0–1. No target-position mask means x=y=0. Every field must exactly match the semantic result of replaying the frozen teacher. Replay necessarily creates a fresh internal request GUID; comparison retains the record's verified transport request ID rather than treating the newly allocated GUID as behavior.

`analysis` holds finite winner/runner-up utilities and margin in 0–1, quality enum, and eligibleActionCount 0–8. These must exactly match the frozen teacher's evaluation. They are **not model inputs**. Quality is 0 Ambiguous, 1 Competitive, 2 Clear. The current frozen teacher reports Ambiguous for no winner or margin below 0.03, Competitive below 0.15, otherwise Clear. Validation uses teacher replay rather than a second implementation of that policy. No sample weights, rejection by quality, soft-label policy, filtering, or rebalancing are chosen in Phase 8.

Metadata sampleId/requestId and all identity fields must be nonblank, at most 128 characters. requestId must parse as a GUID. source is nonempty, at most 128 characters; scenario is at most 128; notes at most 1024. Timestamps are UTC Unix milliseconds, observation >0 and ≤253402300799999. Acceptance must be between observation time and observation+4000 ms inclusive. Sequence is a nonnegative 64-bit integer. Staleness is relative to the recorded acceptance time, **not today's clock**, so historical samples remain replayable. Freshness/state-current evidence for future live collection must be checked at acceptance; an offline record alone cannot independently attest that a scene has not changed.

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

Capability bit order 0–19: Explore, Rest, SeekFood, Flee, ApproachPlayer, Socialize, InspectLocation, InspectObject, Hide, Play, FollowFish, AvoidFish, UseSpeciesAbility, Speak, Inflate, AnchorToPlant, HideInAnemone, Camouflage, Burrow, CleanOtherFish. Only the first eight are teacher action classes; Abstain has no required capability.

FedByPlayer/SoothedByPlayer are Positive Player; StartledByPlayer is Negative Player; Born/StageChanged are Positive LifeEvent; Renamed is Neutral Player. Importance may differ from its initial event default but must remain within 0–10.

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
| Abstain, Explore, Rest, Flee | None (0) | −1 | empty ID, positionMask=0, x=y=0 |
| SeekFood | Food (1) | 0 | Dedicated food slot must be present; empty targetId; exact food position |
| ApproachPlayer | Player (3) | 0 | Dedicated player position slot; approachable state; empty targetId; exact position |
| Socialize | NearbyFish (2) | 0–2 | Present available fish, exact ID; no position in this projection |
| InspectLocation | Location (4) | 0–11 | Present interactable Reef object; exact object ID and position |
| InspectObject | Object (5) | 0–11 | Present interactable object excluding Reef, Food, Wall; exact ID and position |

The model's future outputs can be an action class plus the relevant bounded target slot. No neural GUID output is required. The object category is read from the referenced slot. SeekFood uses its own position slot because nearest food can be known even when the 12-object cap excludes it. No persistent food identity is invented. Target IDs must agree with the selected slot and the teacher's actual selection, not merely name any valid object/fish.

## Feature vector: 398 float32 values

The complete zero-based ordered list is `Captures/TrainingContractV1/feature-layout.tsv`. The encoder appends fields explicitly; it does not discover features by reflection or dictionary iteration.

| Inclusive indices | Contents |
|---|---|
| 0–6 | Seven stats |
| 7–18 | Species one-hot (12) |
| 19–22 | Life stage one-hot (4) |
| 23–27 | Zone one-hot (5) |
| 28–30 | Day phase one-hot (3) |
| 31–36 | Last observed action one-hot (6) |
| 37–38 | Subject x/y |
| 39–44 | Six state flags |
| 45–48 | Food mask, x, y, distance |
| 49–56 | Player flags (4), position mask/x/y/distance (4) |
| 57–62 | Reef, bubble, wall metric mask/value pairs |
| 63–70 | Conditions mask, population, algae/plantHeight/neglect mask/value pairs |
| 71–73 | Hunger/rest/wake thresholds |
| 74–81 | Lock one-hot (8) |
| 82–88 | Owner one-hot (7) |
| 89 | Interruptible |
| 90–98 | Continuing-action one-hot (9) |
| 99–118 | Twenty capability bits |
| 119–124 | Nearest relationship: mask, familiarity, affinity, rivalry, Parent bit, BreedingPartner bit |
| 125–199 | Three fish slots ×25: mask, species(12), stage(4), available, distance, relationship(6) |
| 200–355 | Twelve object slots ×13: mask, category(8), interactable, x, y, distance |
| 356–397 | Three memory slots ×14: mask, type(6), valence(3), category(2), importance, age |

Normalization is pure and never writes gameplay state:

| Raw field | Encoding |
|---|---|
| 0–10 stats, thresholds, relationship values, importance | x / 10 |
| Coordinates | x / 10000; signed −1 through +1 |
| Distances, plant height | d / (d + 10); bounded [0,1) |
| Population | n / (n + 10) |
| Memory age | seconds=ageMs/1000; seconds/(seconds+120) |
| Algae | Already 0–1, unchanged |
| Binary flags, masks, neglect, capability bits | 0/1 |
| Categories | Fixed-width one-hot, masked all-zero if absent |

All calculations use IEEE-754 float32 operations with rounding at each float operation, except memory age uses binary64 intermediates then casts to float32. Negative zero is canonicalized to positive zero. See the standard-library Python reference verifier for exact rounding. This reference verifier validates portable encoding, not all record semantics; the Unity validator remains the semantic authority.

The normalized representation is intentionally a model feature contract, not a lossless archive of every raw float. Very close raw inputs can collapse to the same float32 vector. Retain raw inputs and labels for future conflict analysis; equal fingerprints are duplicate-input candidates, not permission to delete records automatically.

## Validation and replay

`FishTrainingValidator.Validate` returns an empty error array on success or the first diagnostic reason on failure. `RequireValid` throws FormatException for invalid samples. Both encoding and serialization require validation. JSON deserialization additionally enforces strict field/type/array shape and a 256 Ki-character input limit (all reference files are much smaller).

Validation rejects wrong bindings, invalid enums/bitsets, NaN/Infinity, out-of-range values, malformed masks, null/missing/extra JSON fields, non-prefix padding, unsorted/duplicated IDs, impossible geometry, inconsistent player state, malformed memories/relationships, missing/unavailable/out-of-range targets, mismatched subjects/requests/sequences, stale acceptance, unavailable action capabilities, and restriction violations. It reconstructs an immutable detached runtime observation only **after** checking raw input, preventing constructor sanitation from concealing invalid records. It then evaluates the default frozen teacher and compares the full proposal projection and quality analysis exactly. A merely legal but non-winning action is rejected too.

Replay may allocate ordinary managed objects and a transport GUID. It does not query scenes, consume Unity gameplay RNG, recall memories, write saves, change trust/needs/economy, or execute proposals. The reference tests verify save/RNG invariance. All C# additions are under `Assets/Editor/Training`; none ship in player builds. Static data are immutable vocabularies; there are no subscriptions, registries, caches, collectors, or retained session counters. Analysis counters are explicitly instantiated objects.

## Fingerprint and JSON round trip

Fingerprint = lowercase SHA-256 hex of these bytes in sequence:

1. UTF-8 `FINPALS-Features-1.0` followed by one LF byte (no BOM, no length-prefixed string).
2. Little-endian signed int32 feature count, 398.
3. 398 little-endian IEEE-754 float32 values in the documented order; canonical positive zero.

No filesystem order, GUID, sample ID, absolute timestamp, proposal, quality, or analysis metadata is hashed. Relative memory age is intentionally a feature and therefore participates. Identity strings determine stable slot ordering before encoding, but are not themselves embedded in the vector/hash. Fingerprints group model inputs only; teacher/schema compatibility must still be checked separately.

JSON serialization sorts object keys ordinally, preserves array order, writes compact invariant-culture numbers, and round-trips exactly through the approved serializer. Floats must round-trip to the same float32 values; utilities are compared exactly. A trailing newline in reference files is not part of canonical JSON. Python readers use ordinary JSON arrays/objects and numbers; int64 metadata should remain integers. A future JSONL/binary bulk format is not specified or implemented in this phase.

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

These cases were authored with fixed inputs and explicit expected actions, then checked against the frozen teacher. Reference JSON, full utilities, margins, and fingerprints are stored in `Captures/TrainingContractV1`. The recent negative-memory case has a 0.009 margin; removing that memory changes its winner to ApproachPlayer. Further in-memory checks cover Socialize slot 1 and InspectObject slot 4. They are verification cases, never appended to a dataset.

Golden distribution: Abstain 2, every other action 1; Clear 5, Competitive 2, Ambiguous 3. This deliberately small coverage set is not evidence of future dataset balance. `TrainingDistribution` can count validated action/quality labels without filtering, weighting, collection, or rebalancing. The one-time reference authoring helper refuses to overwrite existing JSON baselines; verification does not rewrite them.

## Repeatable checks and next authorization

In idle Unity Edit mode: **Tools → Tiny Tides → Verify Training Contract**, or `Finpals.Training.FishTrainingVerification.Run()`. Run `python Captures/TrainingContractV1/verify_reference_encoding.py` to check the ten portable encodings without Unity/PyTorch/NumPy. Existing Foundation, Memory, Brain, Scenario, Utility, World/Teacher, Inspection, Dialogue, Dialogue Quality, Daily Tasks, Fish Details, Tank Menu, Main Menu, and Sea Glass suites remain unchanged and must continue to pass.

Phase 8 establishes the boundary needed to authorize a later collection phase. It does not authorize or perform collection itself. Before that phase, choose source/scenario coverage, quality weighting/filtering, duplicate/conflicting-label handling, group-aware train/validation/test splits, reproducible generation settings, and a separately versioned bulk format. Those choices must preserve this contract and the frozen teacher or explicitly introduce new versions. Neural architecture, training, inference, and live control remain separate later decisions.
