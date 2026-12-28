using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>Temporary verification probe for desktop input testing. Deleted after tests.</summary>
public class TempPcInputProbe : MonoBehaviour
{
    public static int frames;
    public static int pressFrames;
    public static int heldFrames;
    public static Vector2 lastPos;
    public static string pressLog = "";
    private static readonly List<RaycastResult> hits = new List<RaycastResult>();

    void Update()
    {
        frames++;
#if ENABLE_INPUT_SYSTEM
        Mouse m = Mouse.current;
        if (m == null) { lastPos = new Vector2(-999f, -999f); return; }
        lastPos = m.position.ReadValue();
        if (m.leftButton.isPressed) heldFrames++;
        if (m.leftButton.wasPressedThisFrame)
        {
            pressFrames++;
            StringBuilder sb = new StringBuilder();
            sb.Append("pos=" + lastPos + " held=" + m.leftButton.isPressed);
            EventSystem es = EventSystem.current;
            if (es != null)
            {
                PointerEventData ped = new PointerEventData(es);
                ped.position = lastPos;
                hits.Clear();
                es.RaycastAll(ped, hits);
                sb.Append(" uiHits=" + hits.Count);
                for (int i = 0; i < Mathf.Min(3, hits.Count); i++)
                    sb.Append(":" + hits[i].gameObject.name);
            }
            pressLog = sb.ToString();
        }
#endif
    }
}
