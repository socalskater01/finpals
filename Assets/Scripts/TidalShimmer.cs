using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The TIDAL look on a shop card: the rim and the rarity line roll between deep blue and aqua, a white
// foam crest sweeps along the top edge every few seconds (like a wave going past), and tiny pixel
// bubbles rise off the card. The very first time you see each Tidal item there's a soft whoosh.
// Added by ShopItemCard for items whose ShopRarity is Tidal. Colours: FishRarityStyle.Tidal.
public class TidalShimmer : MonoBehaviour
{
    System.Action<Color> paintRim;
    Graphic label;
    RectTransform rt, crest;
    Image crestImg;
    readonly List<RectTransform> bubbles = new List<RectTransform>();
    readonly List<float> bubbleAge = new List<float>(), bubbleLife = new List<float>();
    float nextBubble;

    public static TidalShimmer Attach(RectTransform card, string id, System.Action<Color> paintRim, Graphic label)
    {
        var s = card.gameObject.AddComponent<TidalShimmer>();
        s.rt = card; s.paintRim = paintRim; s.label = label;
        s.crest = PixelUI.Rect("TidalCrest", card, 0, 0, 16, 2);
        s.crestImg = s.crest.gameObject.AddComponent<Image>();
        s.crestImg.raycastTarget = false;
        s.nextBubble = Random.Range(0.1f, 0.6f);
        string key = "pf_tidal_seen_" + id;                      // a soft whoosh the first time you see it
        if (PlayerPrefs.GetInt(key, 0) == 0)
        {
            PlayerPrefs.SetInt(key, 1); PlayerPrefs.Save();
            AudioManager.Instance?.PlayWhoosh();
        }
        return s;
    }

    void LateUpdate()
    {
        if (rt == null) return;
        float t = Time.unscaledTime;
        paintRim?.Invoke(FishRarityStyle.Tidal(t, 0.5f));
        if (label != null) label.color = FishRarityStyle.Tidal(t, 0.15f);

        // the foam crest rolls along the top edge
        float w = rt.rect.width, along = FishRarityStyle.TidalCrest(t);
        float a = Mathf.Clamp01(1f - Mathf.Abs(along - 0.5f) / 0.8f);
        crest.anchoredPosition = new Vector2(Mathf.Round(Mathf.Lerp(-16f, w, along)), -1f);
        crestImg.color = new Color(FishRarityStyle.TidalFoam.r, FishRarityStyle.TidalFoam.g, FishRarityStyle.TidalFoam.b, along < 0f || along > 1f ? 0f : 0.9f * a);

        // tiny bubbles drift up from the lower half of the card and fade near the top
        nextBubble -= Time.unscaledDeltaTime;
        if (nextBubble <= 0f)
        {
            nextBubble = Random.Range(0.35f, 0.9f);
            RectTransform b = null;
            for (int i = 0; i < bubbles.Count; i++) if (!bubbles[i].gameObject.activeSelf) { b = bubbles[i]; bubbleAge[i] = 0f; bubbleLife[i] = Random.Range(1.2f, 2f); break; }
            if (b == null)
            {
                int size = Random.value < 0.3f ? 3 : 2;
                b = PixelUI.Rect("TidalBubble", rt, 0, 0, size, size);
                var img = b.gameObject.AddComponent<Image>(); img.raycastTarget = false;
                bubbles.Add(b); bubbleAge.Add(0f); bubbleLife.Add(Random.Range(1.2f, 2f));
            }
            b.gameObject.SetActive(true);
            b.anchoredPosition = new Vector2(Mathf.Round(Random.Range(8f, w - 8f)), -Mathf.Round(Random.Range(rt.rect.height * 0.5f, rt.rect.height - 10f)));
            b.SetAsLastSibling();
        }
        for (int i = 0; i < bubbles.Count; i++)
        {
            var b = bubbles[i];
            if (!b.gameObject.activeSelf) continue;
            bubbleAge[i] += Time.unscaledDeltaTime;
            float k = bubbleAge[i] / bubbleLife[i];
            if (k >= 1f || b.anchoredPosition.y > -3f) { b.gameObject.SetActive(false); continue; }
            var p = b.anchoredPosition;
            p.y += 22f * Time.unscaledDeltaTime;
            float wob = Mathf.Sin((bubbleAge[i] + i) * 5f) * 0.4f;
            b.anchoredPosition = new Vector2(p.x + wob * Time.unscaledDeltaTime * 10f, p.y);
            var c = Color.Lerp(FishRarityStyle.TidalAqua, FishRarityStyle.TidalFoam, 0.6f);
            c.a = Mathf.Sin(k * Mathf.PI) * 0.8f;
            b.GetComponent<Image>().color = c;
        }
    }
}
