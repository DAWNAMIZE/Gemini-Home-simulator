using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Small tactile squash on HUD buttons. Works alongside Button's color tint
/// and uses unscaled time so it still reacts while the game is paused.
/// </summary>
public class HudPressBounce : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    [Tooltip("Scale the button shrinks to while held.")]
    public float pressedScale = 0.92f;
    [Tooltip("How quickly the button returns to its normal size.")]
    public float responseSpeed = 18f;

    private Vector3 baseScale = Vector3.one;
    private bool hasBaseScale;
    private bool pressed;

    private void Awake()
    {
        CaptureBaseScale();
    }

    private void OnEnable()
    {
        if (!hasBaseScale) CaptureBaseScale();
        pressed = false;
    }

    private void OnDisable()
    {
        pressed = false;
        if (hasBaseScale) transform.localScale = baseScale;
    }

    private void CaptureBaseScale()
    {
        baseScale = transform.localScale;
        hasBaseScale = true;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        pressed = true;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        pressed = false;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        pressed = false;
    }

    private void Update()
    {
        if (!hasBaseScale) CaptureBaseScale();

        float target = pressed ? pressedScale : 1f;
        float baseX = Mathf.Max(0.0001f, baseScale.x);
        float current = transform.localScale.x / baseX;
        float t = 1f - Mathf.Exp(-Mathf.Max(1f, responseSpeed) * Time.unscaledDeltaTime);
        float next = Mathf.Lerp(current, target, t);
        transform.localScale = baseScale * next;
    }
}
