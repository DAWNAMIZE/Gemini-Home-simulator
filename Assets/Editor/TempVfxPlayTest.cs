using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor;

public static class TempVfxPlayTest
{
    private const string Dir = @"C:\Users\DAWN\AppData\Local\Temp\opencode\";
    private struct Item { public float time; public Action action; }
    private static readonly List<Item> items = new List<Item>();
    private static float clock;
    private static float lastReal;
    private static bool hooked;
    private static bool running;

    public static void Reset()
    {
        items.Clear();
        clock = 0f;
        lastReal = Time.realtimeSinceStartup;
        running = true;
        if (!hooked)
        {
            hooked = true;
            EditorApplication.update += Tick;
        }
    }

    private static void Tick()
    {
        if (!running || !EditorApplication.isPlaying) return;
        float now = Time.realtimeSinceStartup;
        float dt = Mathf.Max(0f, now - lastReal);
        lastReal = now;
        clock += dt;
        for (int i = items.Count - 1; i >= 0; i--)
        {
            if (clock >= items[i].time)
            {
                Action act = items[i].action;
                items.RemoveAt(i);
                try { act(); } catch (Exception ex) { Debug.LogError("TempVfxPlayTest: " + ex); }
            }
        }
        if (items.Count == 0) running = false;
    }

    public static void Shot(float t, string name)
    {
        items.Add(new Item { time = t, action = () => ScreenCapture.CaptureScreenshot(Path.Combine(Dir, name + ".png")) });
    }

    public static void Snap(float t, string label)
    {
        items.Add(new Item { time = t, action = () => WriteSnap(label) });
    }

    public static void Act(float t, Action action)
    {
        items.Add(new Item { time = t, action = action });
    }

    public static void WriteSnap(string label)
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("[" + label + "] t=" + clock.ToString("0.00") + " real=" + Time.realtimeSinceStartup.ToString("0.00") + " timeScale=" + Time.timeScale);
        PlayerVitals pv = UnityEngine.Object.FindFirstObjectByType<PlayerVitals>();
        if (pv != null)
            sb.AppendLine("  player pos=" + pv.transform.position.ToString("0.##") + " health=" + pv.currentHealth.ToString("0.##") + " dead=" + pv.isDead);

        foreach (ParticleSystem ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            string owner = null;
            Transform tr = ps.transform;
            while (tr != null)
            {
                if (tr.name.StartsWith("PW_")) { owner = tr.name; break; }
                tr = tr.parent;
            }
            if (owner != null)
                sb.AppendLine("  PS " + owner + "/" + ps.name + " playing=" + ps.isPlaying + " particles=" + ps.particleCount + " pos=" + ps.transform.position.ToString("0.##"));
        }

        foreach (Light l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (l.transform.root.name.StartsWith("PW_"))
                sb.AppendLine("  LIGHT " + l.transform.root.name + "/" + l.name + " enabled=" + l.enabled + " intensity=" + l.intensity.ToString("0.##") + " range=" + l.range.ToString("0.##"));
        }

        File.AppendAllText(Path.Combine(Dir, "vfx_log.txt"), sb.ToString());
    }

    public static void ClearLog()
    {
        try { File.WriteAllText(Path.Combine(Dir, "vfx_log.txt"), ""); } catch { }
    }
}
