using System.Collections.Generic;
using UnityEngine;

// Watches all fish; when two swim up nose-to-nose (heads close, facing each other,
// both in side view), fades a pixel heart up between them. Per-fish cooldown avoids spam.
public class RomanceHearts : MonoBehaviour
{
    public Sprite heartSprite;
    public float headOffset = 0.8f;    // distance from fish centre to its "nose"
    public float meetDistance = 0.7f;  // how close the two noses must be
    public float cooldown = 6f;
    public float heartScale = 1f;
    public string sortingLayer = "Default";
    public int sortingOrder = 20;

    readonly Dictionary<FishController, float> readyAt = new Dictionary<FishController, float>();

    void Awake() { if (heartSprite == null) heartSprite = Resources.Load<Sprite>("heart"); }

    void Update()
    {
        var all = FishController.All;
        for (int i = 0; i < all.Count; i++)
        {
            for (int j = i + 1; j < all.Count; j++)
            {
                var A = all[i]; var B = all[j];
                if (!Ready(A) || !Ready(B)) continue;
                if (A.IsCourting || B.IsCourting) continue;   // the courtship dance does its own heart
                if (Forward(A) || Forward(B)) continue;      // must be in side view

                float fa = Facing(A), fb = Facing(B);
                if (fa == 0 || fb == 0 || fa == fb) continue; // must face opposite ways

                Vector2 headA = (Vector2)A.transform.position + Vector2.right * fa * headOffset;
                Vector2 headB = (Vector2)B.transform.position + Vector2.right * fb * headOffset;
                // facing TOWARD each other means each one's nose points at the other
                bool towards = (fa > 0 ? B.transform.position.x > A.transform.position.x
                                       : B.transform.position.x < A.transform.position.x);
                if (!towards) continue;
                if (Vector2.Distance(headA, headB) > meetDistance) continue;
                if (Mathf.Abs(A.transform.position.y - B.transform.position.y) > meetDistance) continue;

                SpawnHeart((headA + headB) * 0.5f + Vector2.up * 0.5f);
                A.State.sawFollow = B.State.sawFollow = true;   // seeking out another fish reveals Social
                readyAt[A] = Time.time + cooldown;
                readyAt[B] = Time.time + cooldown;
            }
        }
    }

    bool Ready(FishController f) => !readyAt.TryGetValue(f, out float t) || Time.time >= t;
    static float Facing(FishController f)
    {
        var sr = f.GetComponent<SpriteRenderer>();
        return sr == null ? 0f : (sr.flipX ? -1f : 1f);
    }
    static bool Forward(FishController f)
    {
        var a = f.GetComponent<FishAnimator>();
        return a != null && a.IsForward;
    }

    void SpawnHeart(Vector2 pos)
    {
        if (heartSprite == null) return;
        var go = new GameObject("Heart");
        go.transform.position = pos;
        go.transform.localScale = new Vector3(heartScale, heartScale, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = heartSprite; sr.sortingLayerName = sortingLayer; sr.sortingOrder = sortingOrder;
        go.AddComponent<Heart>();
    }
}
