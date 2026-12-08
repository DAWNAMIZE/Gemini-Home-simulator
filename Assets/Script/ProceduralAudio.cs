using UnityEngine;

/// <summary>
/// Tiny runtime sound synthesizer for interactions that do not ship with an
/// audio clip. Generated clips are cached and reused by every caller.
/// </summary>
public static class ProceduralAudio
{
    private const int SampleRate = 44100;

    private static AudioClip cookingLoop;
    private static AudioClip readyChime;

    /// <summary>
    /// Soft hiss, low rumble and bubbling pops. Four seconds long and
    /// crossfaded at the loop point so it can play uninterrupted.
    /// </summary>
    public static AudioClip CookingLoop
    {
        get
        {
            if (cookingLoop == null) cookingLoop = BuildCookingLoop();
            return cookingLoop;
        }
    }

    /// <summary>A gentle two-note chime used when food is ready.</summary>
    public static AudioClip ReadyChime
    {
        get
        {
            if (readyChime == null) readyChime = BuildReadyChime();
            return readyChime;
        }
    }

    private static AudioClip BuildCookingLoop()
    {
        const float seconds = 4f;
        int totalSamples = Mathf.RoundToInt(SampleRate * seconds);
        int fadeSamples = SampleRate / 20; // 50 ms
        int clipSamples = totalSamples - fadeSamples;
        if (clipSamples <= 0) return null;

        float[] samples = new float[totalSamples];
        System.Random random = new System.Random(7351);

        // Base simmer: filtered noise, kept quiet and dull.
        float lowPass = 0f;
        for (int i = 0; i < totalSamples; i++)
        {
            float white = (float)(random.NextDouble() * 2.0 - 1.0);
            lowPass += (white - lowPass) * 0.08f;
            float hiss = white - lowPass;
            samples[i] = lowPass * 0.10f + hiss * 0.035f;
        }

        // Bubbles scattered around the loop. Wrapping the index keeps every
        // pop inside the clip without a click at the seam.
        int bubbleCount = 18;
        for (int bubble = 0; bubble < bubbleCount; bubble++)
        {
            int start = random.Next(0, totalSamples);
            int length = random.Next(SampleRate / 35, SampleRate / 12 + 1);
            float startFrequency = Mathf.Lerp(240f, 520f, (float)random.NextDouble());
            float endFrequency = Mathf.Lerp(80f, 160f, (float)random.NextDouble());
            float amplitude = Mathf.Lerp(0.05f, 0.16f, (float)random.NextDouble());
            float phase = 0f;

            for (int i = 0; i < length; i++)
            {
                float t = i / (float)length;
                float envelope = Mathf.Sin(Mathf.PI * t);
                envelope *= envelope * Mathf.Exp(-2.2f * t);
                float frequency = Mathf.Lerp(startFrequency, endFrequency, t);
                phase += 2f * Mathf.PI * frequency / SampleRate;
                samples[(start + i) % totalSamples] +=
                    Mathf.Sin(phase) * envelope * amplitude;
            }
        }

        // Slow swell makes the simmer breathe instead of hissing flat. Two
        // full cycles fit the loop exactly.
        for (int i = 0; i < totalSamples; i++)
        {
            float t = i / (float)totalSamples;
            samples[i] *= 0.72f + 0.28f * Mathf.Sin(t * Mathf.PI * 4f + 0.6f);
        }

        // Crossfade the tail into the head so the loop point is seamless.
        for (int i = 0; i < fadeSamples; i++)
        {
            float t = i / (float)fadeSamples;
            samples[i] = samples[i] * t + samples[clipSamples + i] * (1f - t);
        }

        float peak = 0.0001f;
        for (int i = 0; i < clipSamples; i++)
            peak = Mathf.Max(peak, Mathf.Abs(samples[i]));
        float gain = 0.65f / peak;

        float[] clipData = new float[clipSamples];
        for (int i = 0; i < clipSamples; i++) clipData[i] = samples[i] * gain;

        AudioClip clip = AudioClip.Create(
            "Pot Simmer (Generated)", clipSamples, 1, SampleRate, false);
        clip.SetData(clipData, 0);
        return clip;
    }

    private static AudioClip BuildReadyChime()
    {
        const float duration = 0.9f;
        int totalSamples = Mathf.RoundToInt(SampleRate * duration);
        float[] samples = new float[totalSamples];

        float[] notes = { 880f, 1174.66f };
        float[] offsets = { 0f, 0.12f };

        for (int note = 0; note < notes.Length; note++)
        {
            int start = Mathf.RoundToInt(SampleRate * offsets[note]);
            for (int i = start; i < totalSamples; i++)
            {
                float t = (i - start) / (float)SampleRate;
                float envelope = Mathf.Exp(-4.5f * t) * Mathf.Clamp01(t * 90f);
                samples[i] += Mathf.Sin(2f * Mathf.PI * notes[note] * t) *
                              envelope * 0.22f;
            }
        }

        float peak = 0.0001f;
        for (int i = 0; i < totalSamples; i++)
            peak = Mathf.Max(peak, Mathf.Abs(samples[i]));
        float gain = 0.8f / peak;
        for (int i = 0; i < totalSamples; i++) samples[i] *= gain;

        AudioClip clip = AudioClip.Create(
            "Food Ready Chime (Generated)", totalSamples, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
