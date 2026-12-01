using UnityEngine;

// Frame-swap animation for the multi-pose fish sheet. Plays the side swim cycle while
// the fish moves (FishController handles flipX for direction) and switches to the
// forward "hover / breathe" frames when it slows to a hover. Exposes IsForward so a
// bubble emitter can puff bubbles while it faces you. Speed is measured from movement,
// so it reads faster when fleeing and slower at rest.
[RequireComponent(typeof(SpriteRenderer))]
public class FishAnimator : MonoBehaviour
{
    [Header("Frames")]
    public Sprite[] sideCycle;    // face-right swim frames (2)
    public Sprite[] frontCycle;   // face-you hover frames (2)

    [Header("Timing")]
    public float sideFps = 3f;    // 2-frame swim cycle — keep slow so it sways, not vibrates
    public float frontFps = 2.5f;
    public float moveThreshold = 0.5f;   // above -> swim (side); well below -> hover (front)
    public float forwardMinHold = 1.3f;  // once forward, stay at least this long
    public float faceDeadzone = 0.18f;   // min horizontal speed before it turns (kills the twitch)

    public bool IsForward { get; private set; }

    SpriteRenderer sr;
    Vector3 lastPos;
    float vel, vxSmoothed, frameT, modeT;
    bool facingRight = true;
    int idx;

    void Awake() { sr = GetComponent<SpriteRenderer>(); lastPos = transform.position; }

    void LateUpdate()
    {
        float dt = Time.deltaTime; if (dt <= 0f) return;
        Vector3 pos = transform.position;
        Vector3 delta = pos - lastPos; lastPos = pos;
        vel = Mathf.Lerp(vel, delta.magnitude / dt, 0.25f);
        vxSmoothed = Mathf.Lerp(vxSmoothed, delta.x / dt, 0.2f);   // smoothed horizontal velocity
        modeT += dt;

        // Facing: only turn on a real, sustained horizontal move (deadzone + smoothing),
        // so drifting mostly vertically no longer flips the fish back and forth.
        if (!IsForward)
        {
            if (vxSmoothed > faceDeadzone) facingRight = true;
            else if (vxSmoothed < -faceDeadzone) facingRight = false;
            sr.flipX = !facingRight;   // art faces right by default
        }

        // hysteresis between forward hover (slow/rest) and side swim (cruising)
        if (!IsForward && vel < moveThreshold && modeT > 0.5f) { IsForward = true; modeT = 0f; idx = 0; frameT = 0f; }
        else if (IsForward && vel > moveThreshold * 1.8f && modeT > forwardMinHold) { IsForward = false; modeT = 0f; idx = 0; frameT = 0f; }

        var cyc = IsForward ? frontCycle : sideCycle;
        if (cyc == null || cyc.Length == 0) return;

        // Gentle sway: a 2-frame cycle must stay slow or it looks like vibration.
        float fps = IsForward ? frontFps : sideFps * Mathf.Clamp(vel / Mathf.Max(0.01f, moveThreshold), 0.7f, 1.3f);
        frameT += dt * fps;
        while (frameT >= 1f) { frameT -= 1f; idx = (idx + 1) % cyc.Length; }
        sr.sprite = cyc[Mathf.Clamp(idx, 0, cyc.Length - 1)];
    }
}
