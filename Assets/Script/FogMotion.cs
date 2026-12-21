using UnityEngine;

[RequireComponent(typeof(Renderer))]
public class FogMotion : MonoBehaviour
{
    public float scrollSpeed = 0.02f;
    private Renderer rend;
    private Material fogMaterial;
    private bool canScroll;

    float offset;

    void Start()
    {
        rend = GetComponent<Renderer>();
        if (rend == null) return;

        // Cache the instanced material once so Update never touches
        // Renderer.material.
        fogMaterial = rend.material;
        canScroll = fogMaterial != null && fogMaterial.HasProperty("_MainTex");
    }

    void Update()
    {
        if (!canScroll) return;

        offset = Time.time * scrollSpeed;
        fogMaterial.SetTextureOffset("_MainTex", new Vector2(offset, 0));
    }
}
