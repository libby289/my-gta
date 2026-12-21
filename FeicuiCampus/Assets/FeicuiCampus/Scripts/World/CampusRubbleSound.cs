using UnityEngine;
using FeicuiCampus.Combat;

/// <summary>Original mono foley. Build each waveform once per effects root, not on every hit.</summary>
internal static class CampusRubbleSound
{
    private const int Rate = 22050;

    // Optional CC0 recordings: falling rubble for short hits, building collapse for long
    // cascades. Null when the recording pack is absent, letting the synth take over.
    internal static AudioClip RealClip(bool collapse)
    {
        return CampusRealAudio.Get(collapse ? CampusRealAudio.DebsCollapse : CampusRealAudio.DebsDebris);
    }

    // Recorded glass break, layered on short glancing hits that actually throw glazing shards.
    internal static AudioClip RealGlassClip()
    {
        return CampusRealAudio.Get(CampusRealAudio.DebsGlass);
    }

    internal static AudioClip Synthesize(bool collapse)
    {
        var dice = new CampusRubble.Dice(collapse ? 742919 : 315881);
        var pcm = new float[Mathf.RoundToInt(Rate * (collapse ? 3.16f : .86f))];
        // A moving band of noise under the individual fractures. Reject DC and the subsonic tail.
        float body = 0, sub = 0, hiss = 0, flutter = 0;
        for (int i = 0; i < pcm.Length; ++i)
        {
            float n = dice.Range(-1, 1);
            float t = i / (float)pcm.Length;
            sub += .008f * (n - sub);
            body += (collapse ? .032f : .088f) * (n - body);
            hiss += .34f * (n - hiss);
            flutter += .0024f * (n - flutter);
            float envelope = collapse ? Mathf.Min(1, .23f + 4 * t) * (1 - t) : (1 - t) * (1 - t);
            float wash = (body - sub) * 4.3f + (hiss - body) * (.32f - .25f * t);
            pcm[i] = wash * envelope * (.83f + 6 * flutter);
        }

        // Floor failures stagger in time, with progressively lower and longer resonances.
        int floors = collapse ? 7 : 2;
        for (int i = 0; i < floors; ++i)
        {
            float at = i == 0 ? 0 : collapse ? .054f + i * .223f + dice.Range(-.075f, .075f) : .049f;
            float pitch = collapse ? dice.Range(63, 87) - i * 4.3f : 126 - 39 * i;
            float gain = i == 0 ? .88f : dice.Range(.37f, .76f);
            Ring(pcm, at, pitch, collapse ? .44f + .045f * i : .23f, gain, .54f, ref dice);
            Ring(pcm, at + .009f, pitch * 2.35f, .17f, gain * .58f, 1.3f, ref dice);
        }

        // Inharmonic, paired glass partials alternate with gritty, much shorter stone taps.
        int grains = collapse ? 132 : 33;
        for (int i = 0; i < grains; ++i)
        {
            float u = dice.Unit();
            float at = .014f + (collapse ? 2.78f * u : .65f * u * u);
            float gain = dice.Range(.055f, .31f) * (1 - .71f * u);
            if (i % 4 == 0)
            {
                float pitch = dice.Range(1750, 3980);
                Ring(pcm, at, pitch, .157f, gain * .48f, .12f, ref dice);
                Ring(pcm, at, pitch * 1.63f, .089f, gain * .28f, .08f, ref dice);
            }
            else Ring(pcm, at, dice.Range(210, 1260), dice.Range(.023f, .104f), gain, 1.62f, ref dice);
        }

        for (int i = 0; i < pcm.Length; ++i)
        {
            float fade = Mathf.Clamp01(Mathf.Min(i, pcm.Length - 1 - i) / (.005f * Rate));
            pcm[i] = fade * pcm[i] / (.74f + Mathf.Abs(pcm[i]));
        }
        var clip = AudioClip.Create(collapse ? "Slab cascade" : "Stone and glass strike", pcm.Length, 1, Rate, false);
        clip.SetData(pcm, 0);
        return clip;
    }

    private static void Ring(float[] pcm, float at, float hz, float length, float gain, float grit, ref CampusRubble.Dice dice)
    {
        int start = (int)(at * Rate), end = Mathf.Min(pcm.Length, start + (int)(length * Rate));
        float omega = 2 * Mathf.PI * hz / Rate;
        float coefficient = 2 * Mathf.Cos(omega), previous = -Mathf.Sin(omega), wave = 0;
        float decay = Mathf.Exp(-6 / (length * Rate));
        for (int i = start; i < end; ++i)
        {
            float next = coefficient * wave - previous;
            previous = wave;
            wave = next;
            pcm[i] += gain * Mathf.Min(1, (i - start) / 18f) * (wave + grit * dice.Range(-1, 1));
            gain *= decay;
            grit *= .995f;
        }
    }
}
