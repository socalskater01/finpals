using System.Collections.Generic;
using UnityEngine;

// A toy from OLIVE (the HOOP, the BALL). It's a decoration like any other - place it, hold it to
// move it - and fish that trust you play with it now and then (FishTricks): they swim through the
// hoop, or bop the ball so it pops up and drops back down.
[RequireComponent(typeof(Decoration))]
public class FishToy : MonoBehaviour
{
    public enum Kind { Hoop, Ball }
    public static readonly List<FishToy> All = new List<FishToy>();

    public Kind kind = Kind.Hoop;
    public SpriteRenderer body;
    [Tooltip("Where the fish aims (the middle of the ring / the ball), local to the decoration.")]
    public Vector2 aim = new Vector2(0f, 0.55f);

    Decoration deco;
    Vector3 bodyBase;
    float bopT = -1f;
    int spin;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { All.Clear(); }

    void Awake() { deco = GetComponent<Decoration>(); if (body != null) bodyBase = body.transform.localPosition; }
    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() { All.Remove(this); }

    // Is it standing in the tank (bought, placed, not being carried)?
    public bool Ready
    {
        get
        {
            var dm = DecorationManager.Instance;
            if (dm == null || deco == null || deco.Carried || deco.Sinking || dm.Placing) return false;
            var item = dm.catalog.Find(c => c != null && c.id == deco.id);
            return item != null && dm.Owned(item) && dm.Placed(item);
        }
    }

    public Vector2 Aim => (Vector2)transform.position + aim * deco.RowScale;
    public float Depth => deco != null ? deco.RowDepth : 0f;

    // the ball pops up and drops back with a bounce, turning a quarter each hop
    public void Bop() { bopT = 0f; spin = (spin + 1) % 4; AudioManager.Instance?.PlayBubble(); }

    void Update()
    {
        if (body == null || bopT < 0f) return;
        bopT += Time.deltaTime;
        float t = bopT;
        float h = t < 0.7f ? Mathf.Sin(t / 0.7f * Mathf.PI) * 0.7f : t < 1f ? Mathf.Sin((t - 0.7f) / 0.3f * Mathf.PI) * 0.15f : 0f;
        if (t >= 1f) bopT = -1f;
        body.transform.localPosition = bodyBase + new Vector3(0f, Mathf.Round(h * 32f) / 32f, 0f);
        body.transform.localRotation = Quaternion.Euler(0f, 0f, -90f * (spin + (t < 0.7f ? Mathf.Floor(t / 0.35f) : 2)));
    }
}
