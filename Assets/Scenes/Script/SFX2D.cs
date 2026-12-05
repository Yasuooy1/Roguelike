using UnityEngine;

/// <summary>
/// Plays a 2D one-shot AudioClip with spatialBlend = 0 (equal volume in left & right ears,
/// unlike AudioSource.PlayClipAtPoint which creates a 3D spatialized sound).
/// </summary>
public static class SFX2D
{
    public static void Play(AudioClip clip, float volume = 1f)
    {
        if (clip == null) return;

        GameObject obj = new GameObject("SFX2D_" + clip.name);
        AudioSource src = obj.AddComponent<AudioSource>();
        src.clip = clip;
        src.volume = volume;
        src.spatialBlend = 0f;
        src.Play();
        Object.Destroy(obj, clip.length + 0.1f);
    }
}
