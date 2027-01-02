using UnityEngine;

/// <summary>
/// P2-C-Polish 熄炉营地程序化活火星控制器（挂 Prop_CoalStove_Lit）。
/// - 运行期生成 16 枚 1×1（12）/ 1×2（4）点采样像素精灵（PPU=16, SO=42），严格按 0.0625f 整数像素吸附；
/// - 盆口 x∈[-9.5, +9.5] px, y∈[20, 26] px 摇曳上飘 26..44 px，色阶 #F7C65E → #E88B2E → #B53E24；
/// - 同步对 Amber_Glow 做柔和 Alpha 呼吸（0.20..0.28）。
/// </summary>
public class SMDCampfireEmberController : MonoBehaviour
{
    private static readonly Color ColorHot = new Color(0xF7 / 255f, 0xC6 / 255f, 0x5E / 255f, 1f);   // #F7C65E
    private static readonly Color ColorMid = new Color(0xE8 / 255f, 0x8B / 255f, 0x2E / 255f, 1f);   // #E88B2E
    private static readonly Color ColorCool = new Color(0xB5 / 255f, 0x3E / 255f, 0x24 / 255f, 1f);  // #B53E24

    [Header("火星数量与像素基准")]
    public int emberCount = 16;
    public float pixelUnit = 0.0625f;

    [Header("盆口生成与飘升参数（1x 像素）")]
    public Vector2 spawnXRangePx = new Vector2(-9.5f, 9.5f);
    public Vector2 spawnYRangePx = new Vector2(20f, 26f);
    public Vector2 riseHeightRangePx = new Vector2(26f, 44f);
    public Vector2 swayAmpRangePx = new Vector2(1.8f, 4.2f);
    public float cyclePeriod = 2.2f;

    [Header("排序层设置")]
    public int emberSortingOrder = 42;
    public string emberSortingLayerName = "";

    [Header("炉火底光呼吸 (Amber_Glow)")]
    public SpriteRenderer amberGlowRenderer;
    public float glowAlphaMin = 0.20f;
    public float glowAlphaMax = 0.28f;
    public float glowBreathPeriod = 1.8f;

    private struct EmberParticle
    {
        public Transform transform;
        public SpriteRenderer renderer;
        public float progress;
        public float spawnX;
        public float spawnY;
        public float riseHeight;
        public float swayAmp;
        public float swayPhase;
        public float speedMul;
    }

    private EmberParticle[] embers;
    private Texture2D tex1x1;
    private Texture2D tex1x2;
    private Sprite sprite1x1;
    private Sprite sprite1x2;
    private Color baseGlowColor = Color.white;
    private bool glowBaseCaptured;

    private void Awake()
    {
        BuildSprites();
        ResolveAmberGlow();
        SpawnEmbers();
    }

    private void OnEnable()
    {
        if (embers != null)
        {
            for (int i = 0; i < embers.Length; i++)
            {
                if (embers[i].transform != null) embers[i].transform.gameObject.SetActive(true);
            }
        }
    }

    private void Update()
    {
        UpdateEmbers();
        UpdateAmberGlow();
    }

    private void OnDestroy()
    {
        if (sprite1x1 != null) Destroy(sprite1x1);
        if (sprite1x2 != null) Destroy(sprite1x2);
        if (tex1x1 != null) Destroy(tex1x1);
        if (tex1x2 != null) Destroy(tex1x2);
    }

    private void BuildSprites()
    {
        tex1x1 = CreatePixelTexture(1, 1);
        tex1x2 = CreatePixelTexture(1, 2);

        sprite1x1 = Sprite.Create(tex1x1, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 16f);
        sprite1x1.name = "SMD_Ember_1x1";

        sprite1x2 = Sprite.Create(tex1x2, new Rect(0f, 0f, 1f, 2f), new Vector2(0.5f, 0.5f), 16f);
        sprite1x2.name = "SMD_Ember_1x2";
    }

    private static Texture2D CreatePixelTexture(int width, int height)
    {
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        Color32[] pixels = new Color32[width * height];
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = new Color32(255, 255, 255, 255);
        }
        tex.SetPixels32(pixels);
        tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        return tex;
    }

    private void ResolveAmberGlow()
    {
        if (amberGlowRenderer == null)
        {
            Transform direct = transform.Find("Amber_Glow");
            if (direct != null) amberGlowRenderer = direct.GetComponent<SpriteRenderer>();
        }

        if (amberGlowRenderer == null && transform.parent != null)
        {
            Transform sibling = transform.parent.Find("Amber_Glow");
            if (sibling != null) amberGlowRenderer = sibling.GetComponent<SpriteRenderer>();
        }

        if (amberGlowRenderer == null)
        {
            SpriteRenderer[] childRenderers = GetComponentsInChildren<SpriteRenderer>(true);
            for (int i = 0; i < childRenderers.Length; i++)
            {
                if (childRenderers[i] != null &&
                    string.Equals(childRenderers[i].name, "Amber_Glow", System.StringComparison.OrdinalIgnoreCase))
                {
                    amberGlowRenderer = childRenderers[i];
                    break;
                }
            }
        }

        if (amberGlowRenderer != null && !glowBaseCaptured)
        {
            baseGlowColor = amberGlowRenderer.color;
            glowBaseCaptured = true;
        }
    }

    private int ResolveSortingLayerId()
    {
        if (!string.IsNullOrEmpty(emberSortingLayerName))
        {
            return SortingLayer.NameToID(emberSortingLayerName);
        }

        SpriteRenderer selfSr = GetComponent<SpriteRenderer>();
        if (selfSr != null) return selfSr.sortingLayerID;

        SpriteRenderer parentSr = GetComponentInParent<SpriteRenderer>();
        if (parentSr != null) return parentSr.sortingLayerID;

        return 0;
    }

    private void SpawnEmbers()
    {
        int count = Mathf.Max(1, emberCount);
        int sortingLayerId = ResolveSortingLayerId();
        embers = new EmberParticle[count];

        for (int i = 0; i < count; i++)
        {
            GameObject go = new GameObject($"Ember_{i}");
            go.transform.SetParent(transform, false);

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = (i < 12) ? sprite1x1 : sprite1x2;
            sr.sortingLayerID = sortingLayerId;
            sr.sortingOrder = emberSortingOrder;

            EmberParticle p = new EmberParticle
            {
                transform = go.transform,
                renderer = sr,
                progress = i / (float)count
            };
            ResetParticleParams(ref p);
            ApplyParticleVisual(ref p);
            embers[i] = p;
        }
    }

    private void ResetParticleParams(ref EmberParticle p)
    {
        p.spawnX = Random.Range(spawnXRangePx.x, spawnXRangePx.y);
        p.spawnY = Random.Range(spawnYRangePx.x, spawnYRangePx.y);
        p.riseHeight = Random.Range(riseHeightRangePx.x, riseHeightRangePx.y);
        p.swayAmp = Random.Range(swayAmpRangePx.x, swayAmpRangePx.y);
        p.swayPhase = Random.Range(0f, Mathf.PI * 2f);
        p.speedMul = Random.Range(0.85f, 1.15f);
    }

    private void UpdateEmbers()
    {
        if (embers == null) return;
        float invPeriod = 1f / Mathf.Max(0.2f, cyclePeriod);
        float dt = Time.unscaledDeltaTime;

        for (int i = 0; i < embers.Length; i++)
        {
            embers[i].progress += dt * invPeriod * embers[i].speedMul;
            if (embers[i].progress >= 1f)
            {
                embers[i].progress -= Mathf.Floor(embers[i].progress);
                ResetParticleParams(ref embers[i]);
            }
            ApplyParticleVisual(ref embers[i]);
        }
    }

    private void ApplyParticleVisual(ref EmberParticle p)
    {
        if (p.transform == null || p.renderer == null) return;

        float t = Mathf.Clamp01(p.progress);
        float unit = Mathf.Max(0.0001f, pixelUnit);

        float rawX = p.spawnX + Mathf.Sin(t * Mathf.PI * 2f + p.swayPhase) * p.swayAmp;
        float rawY = p.spawnY + t * p.riseHeight;

        float snappedX = Mathf.Round(rawX) * unit;
        float snappedY = Mathf.Round(rawY) * unit;
        p.transform.localPosition = new Vector3(snappedX, snappedY, 0f);

        Color col = t < 0.4f
            ? Color.Lerp(ColorHot, ColorMid, t / 0.4f)
            : Color.Lerp(ColorMid, ColorCool, (t - 0.4f) / 0.6f);

        float alpha = 1f;
        if (t < 0.1f) alpha = t / 0.1f;
        else if (t > 0.7f) alpha = 1f - (t - 0.7f) / 0.3f;

        col.a = Mathf.Clamp01(alpha);
        p.renderer.color = col;
    }

    private void UpdateAmberGlow()
    {
        if (amberGlowRenderer == null) return;
        if (!glowBaseCaptured)
        {
            baseGlowColor = amberGlowRenderer.color;
            glowBaseCaptured = true;
        }

        float period = Mathf.Max(0.2f, glowBreathPeriod);
        float wave = 0.5f + 0.5f * Mathf.Sin((Time.unscaledTime / period) * Mathf.PI * 2f);
        Color c = baseGlowColor;
        c.a = Mathf.Lerp(glowAlphaMin, glowAlphaMax, wave);
        amberGlowRenderer.color = c;
    }
}
